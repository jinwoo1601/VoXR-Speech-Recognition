#include "vosk_bridge.h"
#include "vosk_api.h"
#include "tap.h"
#include "front_end.h"
#include <memory>
#include "result_queue.h"
#include "audio_capture.h"

#include <thread>
#include <atomic>
#include <string>
#include <cstring>
#include <chrono>
#include <cmath>
#include <algorithm>
#include <mutex>
#include <string_view>
#include <vector>
#if !defined(_WIN32)
#include <time.h>
#endif
#include "logging.h"

// --- Static global state (singleton bridge) ---

static VoskModel*       g_model       = nullptr;
static VoskRecognizer*  g_recognizer  = nullptr;
static float            g_sample_rate = 16000.0f;

static TappedRing        g_audio_in;
static ResultQueue       g_result_queue;
static AudioCapture      g_audio_capture;
static std::unique_ptr<voxr::FrontEnd> g_frontend;

static std::atomic<uint32_t> g_fe_seq{0};
static std::atomic<uint64_t> g_fe_input_samples{0};
static std::atomic<uint64_t> g_fe_output_samples{0};
static std::atomic<uint64_t> g_fe_digest{0};
static std::atomic<float>    g_fe_gain_db{0.0f};
static std::atomic<float>    g_fe_pre_rms{0.0f};
static std::atomic<float>    g_fe_post_rms{0.0f};

static std::thread       g_recognition_thread;
static std::atomic<bool> g_running{false};
static std::atomic<bool> g_initialised{false};

// Push mode: audio arrives via vosk_bridge_push_audio instead of a capture
// backend. Owned by the start helper; cleared on stop/destroy so a stale
// flag can never let pushes into a capture session (single-producer ring).
static std::atomic<bool>  g_push_mode{false};
static std::atomic<float> g_input_level{0.0f};

static std::string       g_last_error;
static std::string       g_last_partial;
static bool              g_partial_seen = false;
static QueuedResult      g_current_result;

// Written only while the recognition thread is stopped (the setters refuse a
// running bridge), so the loop reads them without a lock.
static bool              g_partial_words  = false;
static bool              g_partial_timing = false;
static uint64_t          g_partial_calls  = 0;
static std::string       g_partial_json;

struct PartialTiming {
    int64_t off_ns;
    int64_t on_ns;
};
static std::mutex                 g_timing_mutex;
static std::vector<PartialTiming> g_timings;

// Bridge timing: input samples the loop has read this session (reset at each
// session start, held after stop for vosk_bridge_get_consumed), decoder
// samples fed since the recognizer was created (Vosk's word times run on
// across vosk_recognizer_reset), and that decoder count at session start —
// the session's word-time origin. Every queued result carries the first and
// the last.
static std::atomic<int64_t> g_consumed{0};
static int64_t              g_decoder_fed    = 0;
static int64_t              g_session_origin = 0;

// Processing buffer sizes
static constexpr uint32_t kReadChunkSize = 4096;       // 48 kHz samples per read (~85 ms)
static constexpr uint32_t kInt16Capacity = kReadChunkSize / voxr::Decimator::kFactor + voxr::FrontEnd::kFrameSamples;

static void reset_pipeline() {
    g_audio_in.ring.Reset();
    g_result_queue.Clear();
    g_last_partial.clear();
    g_partial_seen = false;
}

// The "partial" value of a partial result, still escaped; the whole json where
// it has none. Partial words change the json on every decode, so the dedupe
// keys on this.
static std::string_view partial_text(std::string_view json) {
    constexpr std::string_view key = "\"partial\"";
    auto space = [&](size_t i) {
        while (i < json.size() && (json[i] == ' ' || json[i] == '\n' || json[i] == '\r' || json[i] == '\t'))
            ++i;
        return i;
    };
    for (size_t at = json.find(key); at != std::string_view::npos; at = json.find(key, at + 1)) {
        size_t i = space(at + key.size());
        if (i >= json.size() || json[i] != ':')
            continue;
        i = space(i + 1);
        if (i >= json.size() || json[i] != '"')
            continue;
        size_t start = ++i;
        while (i < json.size() && json[i] != '"')
            i += json[i] == '\\' ? 2 : 1;
        return json.substr(start, std::min(i, json.size()) - start);
    }
    return json;
}

// The Android link resolves the C++ runtime against libvosk.so's exports, which
// lack std::chrono::steady_clock::now, so the timer reads the clock directly there.
static int64_t now_ns() {
#if defined(_WIN32)
    return std::chrono::duration_cast<std::chrono::nanoseconds>(
        std::chrono::steady_clock::now().time_since_epoch()).count();
#else
    timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return static_cast<int64_t>(ts.tv_sec) * 1000000000 + ts.tv_nsec;
#endif
}

static const char* partial_result() {
    if (!g_partial_timing)
        return vosk_recognizer_partial_result(g_recognizer);

    const bool on_first = (g_partial_calls++ & 1u) != 0u;
    PartialTiming timing{};
    const char* kept = nullptr;
    for (int pass = 0; pass < 2; ++pass) {
        const bool on = (pass == 0) == on_first;
        vosk_recognizer_set_partial_words(g_recognizer, on ? 1 : 0);
        const int64_t t0 = now_ns();
        const char* json = vosk_recognizer_partial_result(g_recognizer);
        const int64_t ns = now_ns() - t0;
        (on ? timing.on_ns : timing.off_ns) = ns;
        if (on == g_partial_words && json) {
            g_partial_json = json;
            kept = g_partial_json.c_str();
        }
    }
    vosk_recognizer_set_partial_words(g_recognizer, g_partial_words ? 1 : 0);
    {
        std::lock_guard<std::mutex> lock(g_timing_mutex);
        g_timings.push_back(timing);
    }
    return kept;
}

static void configure_recognizer() {
    vosk_recognizer_set_words(g_recognizer, 1);
    vosk_recognizer_set_partial_words(g_recognizer, g_partial_words ? 1 : 0);
}

static void publish_frontend_stats() {
    voxr::FrontEnd::Stats stats = g_frontend->GetStats();
    uint32_t seq = g_fe_seq.load(std::memory_order_relaxed);
    g_fe_seq.store(seq + 1, std::memory_order_relaxed);
    std::atomic_thread_fence(std::memory_order_release);
    g_fe_input_samples.store(stats.input_samples, std::memory_order_relaxed);
    g_fe_output_samples.store(stats.output_samples, std::memory_order_relaxed);
    g_fe_digest.store(stats.digest, std::memory_order_relaxed);
    g_fe_gain_db.store(stats.gain_db, std::memory_order_relaxed);
    g_fe_pre_rms.store(stats.pre_rms, std::memory_order_relaxed);
    g_fe_post_rms.store(stats.post_rms, std::memory_order_relaxed);
    g_fe_seq.store(seq + 2, std::memory_order_release);
}

// --- Recognition thread ---

static void recognition_loop() {
    float read_buf[kReadChunkSize];
    int16_t int16_buf[kInt16Capacity];

    LOGI("Recognition thread started");

    while (g_running.load(std::memory_order_acquire)) {
        if (!g_push_mode.load(std::memory_order_acquire) &&
            g_audio_capture.HasError()) {
            LOGE("Audio capture error detected, stopping recognition");
            g_result_queue.Push(
                std::string("{\"error\": \"audio device error\", \"code\": ")
                    + std::to_string(VOSK_BRIDGE_ERR_AUDIO_DEVICE_UNAVAIL) + "}",
                false, g_consumed.load(std::memory_order_relaxed), g_session_origin);
            break;
        }

        uint32_t read_count = g_audio_in.ring.Read(read_buf, kReadChunkSize);

        if (read_count == 0) {
            std::this_thread::sleep_for(std::chrono::milliseconds(10));
            continue;
        }

        g_consumed += read_count;

        {
            float sum_sq = 0.0f;
            for (uint32_t i = 0; i < read_count; ++i)
                sum_sq += read_buf[i] * read_buf[i];
            float chunk_rms = std::sqrt(sum_sq / static_cast<float>(read_count));
            float pre_dsp_rate = g_sample_rate * voxr::Decimator::kFactor;
            float chunk_ms = static_cast<float>(read_count) * 1000.0f / pre_dsp_rate;
            float alpha = 1.0f - std::exp(-chunk_ms / 300.0f);
            float level = g_input_level.load(std::memory_order_relaxed);
            g_input_level.store(level + alpha * (chunk_rms - level),
                                std::memory_order_relaxed);
        }

        int count = g_frontend->Process(read_buf, static_cast<int>(read_count), int16_buf, kInt16Capacity);
        publish_frontend_stats();

        if (count > 0) {
            int result = vosk_recognizer_accept_waveform_s(
                g_recognizer, int16_buf, count);
            g_decoder_fed += count;

            if (result == 1) {
                const char* json = vosk_recognizer_result(g_recognizer);
                if (json)
                    g_result_queue.Push(std::string(json), true,
                                        g_consumed.load(std::memory_order_relaxed),
                                        g_session_origin);
                else
                    LOGE("vosk_recognizer_result returned NULL");
            } else {
                const char* json = partial_result();
                const std::string_view text = json ? partial_text(json) : std::string_view();
                if (json && (!g_partial_seen || text != g_last_partial)) {
                    g_last_partial.assign(text);
                    g_partial_seen = true;
                    g_result_queue.Push(std::string(json), false,
                                        g_consumed.load(std::memory_order_relaxed),
                                        g_session_origin);
                }
            }
        }

        if (g_audio_in.ring.CheckOverflow()) {
            g_result_queue.Push(
                std::string("{\"error\": \"ring buffer overflow\", \"code\": ")
                    + std::to_string(VOSK_BRIDGE_ERR_RING_BUFFER_OVERFLOW) + "}",
                false, g_consumed.load(std::memory_order_relaxed), g_session_origin);
            LOGI("Ring buffer overflow detected");
        }
    }

    g_running.store(false, std::memory_order_release);

    const char* final_json = vosk_recognizer_final_result(g_recognizer);
    if (final_json)
        g_result_queue.Push(std::string(final_json), true,
                            g_consumed.load(std::memory_order_relaxed), g_session_origin);
    else
        LOGE("vosk_recognizer_final_result returned NULL");

    LOGI("Recognition thread exiting");
}

static int start_internal(bool start_capture) {
    g_last_error.clear();

    if (!g_initialised.load(std::memory_order_acquire) || !g_recognizer)
        return VOSK_BRIDGE_ERR_NOT_INITIALISED;

    if (g_running.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_ALREADY_RUNNING;

    reset_pipeline();
    g_frontend->BeginStream();
    publish_frontend_stats();
    g_consumed = 0;
    g_session_origin = g_decoder_fed;
    g_input_level.store(0.0f, std::memory_order_relaxed);
    g_push_mode.store(!start_capture, std::memory_order_release);

    if (start_capture) {
        int audio_result = g_audio_capture.Start(&g_audio_in);
        if (audio_result != VOSK_BRIDGE_OK) {
            g_last_error = "Failed to start audio capture";
            g_push_mode.store(false, std::memory_order_release);
            return audio_result;
        }
    }

    g_running.store(true, std::memory_order_release);
    g_recognition_thread = std::thread(recognition_loop);

    LOGI("Recognition started%s", start_capture ? "" : " (push mode)");
    return VOSK_BRIDGE_OK;
}

// --- Bridge C API implementation ---

extern "C" {

int vosk_bridge_init(const char* model_path, float sample_rate,
                     float mic_gain_target_db) {
    g_last_error.clear();

    if (!model_path) {
        g_last_error = "model_path is null";
        return VOSK_BRIDGE_ERR_MODEL_LOAD_FAILED;
    }

    if (g_initialised.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_ALREADY_INITIALISED;

    vosk_set_log_level(-1);

    g_model = vosk_model_new(model_path);
    if (!g_model) {
        g_last_error = "vosk_model_new() returned NULL for path: " + std::string(model_path);
        LOGE("%s", g_last_error.c_str());
        return VOSK_BRIDGE_ERR_MODEL_LOAD_FAILED;
    }

    g_sample_rate = sample_rate;
    g_recognizer = vosk_recognizer_new(g_model, g_sample_rate);
    g_decoder_fed = 0;
    if (!g_recognizer) {
        g_last_error = "vosk_recognizer_new() returned NULL";
        LOGE("%s", g_last_error.c_str());
        vosk_model_free(g_model);
        g_model = nullptr;
        return VOSK_BRIDGE_ERR_MODEL_LOAD_FAILED;
    }

    g_partial_words = false;
    g_partial_timing = false;
    configure_recognizer();

    try {
        g_frontend = std::make_unique<voxr::FrontEnd>(mic_gain_target_db);
    } catch (...) {
        g_last_error = "voxr::FrontEnd construction failed";
        LOGE("%s", g_last_error.c_str());
        vosk_recognizer_free(g_recognizer);
        g_recognizer = nullptr;
        vosk_model_free(g_model);
        g_model = nullptr;
        return VOSK_BRIDGE_ERR_MODEL_LOAD_FAILED;
    }
    publish_frontend_stats();

    reset_pipeline();

    g_initialised.store(true, std::memory_order_release);
    LOGI("Bridge initialised: model=%s, sample_rate=%.0f, agc_target=%.1f dB",
         model_path, sample_rate, mic_gain_target_db);
    return VOSK_BRIDGE_OK;
}

void vosk_bridge_destroy() {
    g_audio_in.tap.Clear();

    if (!g_initialised.load(std::memory_order_acquire))
        return;

    g_running.store(false, std::memory_order_release);
    g_audio_capture.Stop();
    if (g_recognition_thread.joinable())
        g_recognition_thread.join();

    g_push_mode.store(false, std::memory_order_release);
    g_input_level.store(0.0f, std::memory_order_relaxed);

    if (g_recognizer) {
        vosk_recognizer_free(g_recognizer);
        g_recognizer = nullptr;
    }

    if (g_model) {
        vosk_model_free(g_model);
        g_model = nullptr;
    }

    g_frontend->Reset();
    publish_frontend_stats();
    reset_pipeline();

    g_partial_words = false;
    g_partial_timing = false;
    {
        std::lock_guard<std::mutex> lock(g_timing_mutex);
        g_timings.clear();
    }

    g_initialised.store(false, std::memory_order_release);
    LOGI("Bridge destroyed");
}

int vosk_bridge_start() {
    return start_internal(true);
}

int vosk_bridge_start_push() {
    return start_internal(false);
}

void vosk_bridge_stop() {
    g_running.store(false, std::memory_order_release);
    g_audio_capture.Stop();

    if (g_recognition_thread.joinable())
        g_recognition_thread.join();

    g_push_mode.store(false, std::memory_order_release);
    g_input_level.store(0.0f, std::memory_order_relaxed);

    LOGI("Recognition stopped");
}

int vosk_bridge_reset() {
    g_last_error.clear();

    if (!g_initialised.load(std::memory_order_acquire) || !g_recognizer)
        return VOSK_BRIDGE_ERR_NOT_INITIALISED;

    bool was_running = g_running.load(std::memory_order_acquire);
    bool was_push    = g_push_mode.load(std::memory_order_acquire);
    if (was_running)
        vosk_bridge_stop();

    vosk_recognizer_reset(g_recognizer);
    g_frontend->Reset();
    publish_frontend_stats();

    if (was_running) {
        int restart = start_internal(!was_push);
        if (restart != VOSK_BRIDGE_OK)
            return restart;
    }

    return VOSK_BRIDGE_OK;
}

int vosk_bridge_push_audio(const float* samples, uint32_t count) {
    if (!g_initialised.load(std::memory_order_acquire))
        return -VOSK_BRIDGE_ERR_NOT_INITIALISED;

    if (!g_running.load(std::memory_order_acquire) ||
        !g_push_mode.load(std::memory_order_acquire))
        return -VOSK_BRIDGE_ERR_NOT_RUNNING;

    if (!samples || count == 0)
        return 0;

    // Clamp to free space so pushed audio is never overwritten: a short
    // write tells the caller to drain and retry (capture backends instead
    // overwrite oldest and flag overflow). Writing up to capacity exactly
    // is safe — the overflow checks use strict '>'.
    uint32_t free_space = RingBuffer<float>::kCapacity - g_audio_in.ring.Available();
    uint32_t to_write = std::min(count, free_space);
    if (to_write > 0)
        g_audio_in.Write(samples, to_write);
    return static_cast<int>(to_write);
}

int vosk_bridge_tap_arm(void) {
    g_audio_in.tap.Arm();
    return VOSK_BRIDGE_OK;
}

void vosk_bridge_tap_disarm(void) {
    g_audio_in.tap.Disarm();
}

int vosk_bridge_tap_drain(float* out, int capacity) {
    if (!out || capacity <= 0)
        return 0;
    return static_cast<int>(g_audio_in.tap.Drain(out, static_cast<uint32_t>(capacity)));
}

int vosk_bridge_tap_is_armed(void) {
    return g_audio_in.tap.Armed() ? 1 : 0;
}

int vosk_bridge_tap_overflowed(void) {
    return g_audio_in.tap.TapOverflowed() ? 1 : 0;
}

int vosk_bridge_tap_ring_overflowed(void) {
    return g_audio_in.tap.RingOverflowed() ? 1 : 0;
}

#if defined(VOSK_BRIDGE_TEST_SEAMS)
int vosk_bridge_test_write_unpaced(const float* samples, uint32_t count) {
    if (!g_running.load(std::memory_order_acquire) ||
        !g_push_mode.load(std::memory_order_acquire))
        return -VOSK_BRIDGE_ERR_NOT_RUNNING;
    if (!samples || count > RingBuffer<float>::kCapacity)
        return 0;
    g_audio_in.Write(samples, count);
    return static_cast<int>(count);
}
#endif

float vosk_bridge_get_input_level() {
    return g_input_level.load(std::memory_order_relaxed);
}

int vosk_bridge_set_grammar(const char* grammar_json) {
    g_last_error.clear();

    if (!g_initialised.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_NOT_INITIALISED;

    if (g_running.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_ALREADY_RUNNING;

    // Built before the old one is freed, so a refused grammar keeps the old recognizer.
    VoskRecognizer* recognizer = (grammar_json && grammar_json[0] != '\0')
        ? vosk_recognizer_new_grm(g_model, g_sample_rate, grammar_json)
        : vosk_recognizer_new(g_model, g_sample_rate);
    if (!recognizer) {
        g_last_error = "vosk_recognizer_new failed during set_grammar; the previous grammar is kept";
        LOGE("%s", g_last_error.c_str());
        return VOSK_BRIDGE_ERR_MODEL_LOAD_FAILED;
    }

    vosk_recognizer_free(g_recognizer);
    g_recognizer = recognizer;
    g_decoder_fed = 0;
    configure_recognizer();

    LOGI("Grammar %s", (grammar_json && grammar_json[0] != '\0') ? "applied" : "cleared");
    return VOSK_BRIDGE_OK;
}

static int check_stopped() {
    if (!g_initialised.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_NOT_INITIALISED;
    if (g_running.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_ALREADY_RUNNING;
    return VOSK_BRIDGE_OK;
}

int vosk_bridge_set_partial_words(int enabled) {
    int rc = check_stopped();
    if (rc != VOSK_BRIDGE_OK)
        return rc;
    if (!g_recognizer)
        return VOSK_BRIDGE_ERR_NOT_INITIALISED;
    g_partial_words = enabled != 0;
    configure_recognizer();
    return VOSK_BRIDGE_OK;
}

int vosk_bridge_set_partial_timing(int enabled) {
    int rc = check_stopped();
    if (rc != VOSK_BRIDGE_OK)
        return rc;
    g_partial_timing = enabled != 0;
    g_partial_calls = 0;
    return VOSK_BRIDGE_OK;
}

int vosk_bridge_take_partial_timings(int64_t* out_off_ns, int64_t* out_on_ns, int capacity) {
    if (!out_off_ns || !out_on_ns || capacity <= 0)
        return 0;
    std::lock_guard<std::mutex> lock(g_timing_mutex);
    const size_t n = std::min(g_timings.size(), static_cast<size_t>(capacity));
    for (size_t i = 0; i < n; ++i) {
        out_off_ns[i] = g_timings[i].off_ns;
        out_on_ns[i] = g_timings[i].on_ns;
    }
    g_timings.erase(g_timings.begin(), g_timings.begin() + static_cast<std::ptrdiff_t>(n));
    return static_cast<int>(n);
}

int vosk_bridge_has_result() {
    return g_result_queue.HasResult() ? 1 : 0;
}

const char* vosk_bridge_get_result(int* out_is_final, int* out_length) {
    if (!g_result_queue.Pop(g_current_result))
        return nullptr;
    if (out_is_final)
        *out_is_final = g_current_result.is_final ? 1 : 0;
    if (out_length)
        *out_length = static_cast<int>(g_current_result.json.size());
    return g_current_result.json.c_str();
}

void vosk_bridge_get_result_position(int64_t* out_consumed, int64_t* out_origin) {
    if (out_consumed)
        *out_consumed = g_current_result.consumed;
    if (out_origin)
        *out_origin = g_current_result.origin;
}

int64_t vosk_bridge_get_consumed(void) {
    return g_consumed.load(std::memory_order_acquire);
}

int vosk_bridge_get_frontend_stats(uint64_t* out_input_samples, uint64_t* out_output_samples,
                                   uint64_t* out_digest, float* out_gain_db,
                                   float* out_pre_rms, float* out_post_rms) {
    if (!g_initialised.load(std::memory_order_acquire))
        return VOSK_BRIDGE_ERR_NOT_INITIALISED;

    uint32_t before = 0;
    uint32_t after = 0;
    uint64_t input_samples = 0;
    uint64_t output_samples = 0;
    uint64_t digest = 0;
    float gain_db = 0.0f;
    float pre_rms = 0.0f;
    float post_rms = 0.0f;
    do {
        before = g_fe_seq.load(std::memory_order_acquire);
        input_samples = g_fe_input_samples.load(std::memory_order_relaxed);
        output_samples = g_fe_output_samples.load(std::memory_order_relaxed);
        digest = g_fe_digest.load(std::memory_order_relaxed);
        gain_db = g_fe_gain_db.load(std::memory_order_relaxed);
        pre_rms = g_fe_pre_rms.load(std::memory_order_relaxed);
        post_rms = g_fe_post_rms.load(std::memory_order_relaxed);
        std::atomic_thread_fence(std::memory_order_acquire);
        after = g_fe_seq.load(std::memory_order_relaxed);
    } while ((before & 1u) != 0u || before != after);

    if (out_input_samples)
        *out_input_samples = input_samples;
    if (out_output_samples)
        *out_output_samples = output_samples;
    if (out_digest)
        *out_digest = digest;
    if (out_gain_db)
        *out_gain_db = gain_db;
    if (out_pre_rms)
        *out_pre_rms = pre_rms;
    if (out_post_rms)
        *out_post_rms = post_rms;
    return VOSK_BRIDGE_OK;
}

int vosk_bridge_is_running() {
    return g_running.load(std::memory_order_acquire) ? 1 : 0;
}

int vosk_bridge_is_initialised() {
    return g_initialised.load(std::memory_order_acquire) ? 1 : 0;
}

int vosk_bridge_get_error(char* buf, int buf_size) {
    if (!buf || buf_size <= 0)
        return 0;

    int len = static_cast<int>(g_last_error.size());
    int copy_len = (len < buf_size - 1) ? len : buf_size - 1;
    std::memcpy(buf, g_last_error.c_str(), copy_len);
    buf[copy_len] = '\0';
    return copy_len;
}

} // extern "C"
