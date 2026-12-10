// ============================================================================
// Purpose:  Desktop push-mode check of the recorder's tap (r5-tap): every
//           fixture drains byte for byte, dormant and partial windows, tap and
//           ring overflow, and the lifecycle, reported as JSON
// Layer:    NativeBridge.Harness
// Owns:     (executable entry point, no public types)
// Depends:  WavData, LoadWav, vosk_bridge C ABI (tap exports, test seam)
// ============================================================================

#include "vosk_bridge.h"
#include "wav_reader.h"

#include <nlohmann/json.hpp>

#include <algorithm>
#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <filesystem>
#include <string>
#include <thread>
#include <vector>

using nlohmann::ordered_json;

namespace {

constexpr float kDecoderRate = 16000.0f;
constexpr float kGainDb = -18.0f;
constexpr uint32_t kPushChunk = 4800;
constexpr uint32_t kSeamChunk = 4096;
constexpr uint32_t kMainRingCapacity = 65536;

struct Results {
    std::vector<std::string> finals;
    int ring_overflow_errors = 0;
};

Results g_results;

void DrainResults() {
    int is_final = 0;
    int length = 0;
    const char* p = nullptr;
    while ((p = vosk_bridge_get_result(&is_final, &length)) != nullptr) {
        std::string json(p, static_cast<size_t>(length));
        if (json.find("\"code\": " + std::to_string(VOSK_BRIDGE_ERR_RING_BUFFER_OVERFLOW)) != std::string::npos)
            ++g_results.ring_overflow_errors;
        else if (is_final)
            g_results.finals.push_back(std::move(json));
    }
}

bool Push(const float* data, size_t count) {
    size_t offset = 0;
    while (offset < count) {
        const uint32_t chunk = static_cast<uint32_t>(std::min<size_t>(kPushChunk, count - offset));
        const int written = vosk_bridge_push_audio(data + offset, chunk);
        if (written < 0)
            return false;
        offset += static_cast<size_t>(written);
        if (written == 0) {
            DrainResults();
            std::this_thread::sleep_for(std::chrono::milliseconds(1));
        }
    }
    DrainResults();
    return true;
}

bool Push(const std::vector<float>& samples, size_t from, size_t to) {
    return Push(samples.data() + from, to - from);
}

std::vector<float> DrainTap() {
    std::vector<float> out;
    std::vector<float> buf(8192);
    int n = 0;
    while ((n = vosk_bridge_tap_drain(buf.data(), static_cast<int>(buf.size()))) > 0)
        out.insert(out.end(), buf.begin(), buf.begin() + n);
    return out;
}

bool SameBytes(const std::vector<float>& a, const float* b, size_t count) {
    return a.size() == count && (count == 0 || std::memcmp(a.data(), b, count * sizeof(float)) == 0);
}

bool SameBytes(const std::vector<float>& a, const std::vector<float>& b) {
    return SameBytes(a, b.data(), b.size());
}

std::vector<float> Noise(size_t count, uint32_t seed) {
    std::vector<float> out(count);
    uint32_t x = seed;
    for (float& s : out) {
        x = x * 1664525u + 1013904223u;
        s = static_cast<float>(static_cast<int32_t>(x >> 8) - (1 << 23)) / static_cast<float>(1 << 25);
    }
    return out;
}

bool WaitForRingOverflowError(int before) {
    for (int i = 0; i < 500; ++i) {
        DrainResults();
        if (g_results.ring_overflow_errors > before)
            return true;
        std::this_thread::sleep_for(std::chrono::milliseconds(10));
    }
    return false;
}

struct Case {
    ordered_json report = ordered_json::object();
    bool pass = true;

    explicit Case(const char* name) { report["name"] = name; }

    void Check(const char* what, bool ok) {
        report["checks"][what] = ok;
        pass = pass && ok;
    }

    ordered_json Done() {
        report["pass"] = pass;
        return report;
    }
};

bool Flags(int armed, int tap_overflow, int ring_overflow) {
    return vosk_bridge_tap_is_armed() == armed &&
           vosk_bridge_tap_overflowed() == tap_overflow &&
           vosk_bridge_tap_ring_overflowed() == ring_overflow;
}

ordered_json Dormant(const std::vector<float>& wav) {
    Case c("dormant");
    c.Check("never armed", Flags(0, 0, 0));
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("push ok", Push(wav, 0, wav.size()));
    vosk_bridge_stop();
    const std::vector<float> drained = DrainTap();
    c.report["pushed"] = wav.size();
    c.report["drained"] = drained.size();
    c.Check("nothing to drain", drained.empty());
    c.Check("flags clear", Flags(0, 0, 0));
    return c.Done();
}

ordered_json DestroyWhileArmed(const std::vector<float>& wav) {
    Case c("lifecycle: destroy while armed and running");
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("push ok", Push(wav, 0, wav.size() / 2));
    vosk_bridge_destroy();
    c.Check("destroy disarms and clears flags", Flags(0, 0, 0));
    c.Check("destroy discards samples", DrainTap().empty());
    return c.Done();
}

ordered_json ArmBeforeInit(const std::string& model, const std::vector<float>& wav, bool& initialised) {
    Case c("lifecycle: arm before init and start, drain after stop");
    c.Check("arm before init ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("armed before init", Flags(1, 0, 0));
    c.Check("drain before init is empty", DrainTap().empty());
    initialised = vosk_bridge_init(model.c_str(), kDecoderRate, kGainDb) == VOSK_BRIDGE_OK;
    c.Check("init ok", initialised);
    c.Check("init keeps armed", Flags(1, 0, 0));
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("start_push keeps armed", Flags(1, 0, 0));
    c.Check("push ok", Push(wav, 0, wav.size()));
    vosk_bridge_stop();
    c.Check("stop keeps armed", Flags(1, 0, 0));
    const std::vector<float> drained = DrainTap();
    c.report["pushed"] = wav.size();
    c.report["drained"] = drained.size();
    c.Check("drain after stop equals pushed", SameBytes(drained, wav));
    vosk_bridge_tap_disarm();
    c.Check("disarm", Flags(0, 0, 0));
    return c.Done();
}

ordered_json StartCapture() {
    Case c("lifecycle: start and stop in capture mode (stub backend)");
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("start ok", vosk_bridge_start() == VOSK_BRIDGE_OK);
    c.Check("start keeps armed", Flags(1, 0, 0));
    vosk_bridge_stop();
    DrainResults();
    c.Check("stop keeps armed", Flags(1, 0, 0));
    c.Check("stub produced nothing", DrainTap().empty());
    vosk_bridge_tap_disarm();
    return c.Done();
}

ordered_json ResetWhileArmed(const std::vector<float>& a, const std::vector<float>& b) {
    Case c("lifecycle: reset while armed and running");
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("push a ok", Push(a, 0, a.size()));
    c.Check("reset ok", vosk_bridge_reset() == VOSK_BRIDGE_OK);
    c.Check("reset keeps armed", Flags(1, 0, 0));
    c.Check("still running in push mode", vosk_bridge_is_running() == 1);
    c.Check("push b ok", Push(b, 0, b.size()));
    vosk_bridge_stop();
    std::vector<float> both(a);
    both.insert(both.end(), b.begin(), b.end());
    const std::vector<float> drained = DrainTap();
    c.report["pushed"] = both.size();
    c.report["drained"] = drained.size();
    c.Check("drain equals a then b", SameBytes(drained, both));
    vosk_bridge_tap_disarm();
    return c.Done();
}

ordered_json PartialWindow(const std::vector<float>& wav) {
    Case c("partial window: arm and disarm partway through a push");
    const size_t arm_at = wav.size() / 3;
    const size_t disarm_at = 2 * wav.size() / 3;
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("push before arm ok", Push(wav, 0, arm_at));
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("push while armed ok", Push(wav, arm_at, disarm_at));
    vosk_bridge_tap_disarm();
    c.Check("push after disarm ok", Push(wav, disarm_at, wav.size()));
    vosk_bridge_stop();
    const std::vector<float> drained = DrainTap();
    c.report["window"] = {arm_at, disarm_at};
    c.report["drained"] = drained.size();
    c.Check("drain equals the armed window", SameBytes(drained, wav.data() + arm_at, disarm_at - arm_at));
    c.Check("flags clear", Flags(0, 0, 0));
    return c.Done();
}

ordered_json Fixture(const std::string& name, const std::vector<float>& wav) {
    Case c("fixture");
    c.report["file"] = name;
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);

    std::atomic<bool> pushing_done{false};
    std::vector<float> drained;
    std::thread drainer([&] {
        std::vector<float> buf(4096);
        for (;;) {
            const bool last = pushing_done.load(std::memory_order_acquire);
            const int n = vosk_bridge_tap_drain(buf.data(), static_cast<int>(buf.size()));
            if (n > 0) {
                drained.insert(drained.end(), buf.begin(), buf.begin() + n);
                continue;
            }
            if (last)
                return;
            std::this_thread::sleep_for(std::chrono::milliseconds(1));
        }
    });
    c.Check("push ok", Push(wav, 0, wav.size()));
    vosk_bridge_tap_disarm();
    pushing_done.store(true, std::memory_order_release);
    drainer.join();
    vosk_bridge_stop();
    DrainResults();

    c.report["pushed"] = wav.size();
    c.report["drained"] = drained.size();
    c.Check("equal sample count", drained.size() == wav.size());
    c.Check("equal bytes", SameBytes(drained, wav));
    c.Check("flags clear", Flags(0, 0, 0));
    return c.Done();
}

ordered_json TapOverflow(uint32_t& capacity) {
    Case c("tap overflow: pushed past capacity, never drained");
    const std::vector<float> noise = Noise(400000, 0x7a9u);
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("push ok", Push(noise, 0, noise.size()));
    c.Check("tap overflow set, ring overflow clear", Flags(1, 1, 0));
    vosk_bridge_stop();
    const std::vector<float> drained = DrainTap();
    capacity = static_cast<uint32_t>(drained.size());
    c.report["pushed"] = noise.size();
    c.report["drained"] = drained.size();
    c.Check("capacity at least the main ring's", capacity >= kMainRingCapacity && capacity < noise.size());
    c.Check("drained is a gapless prefix", SameBytes(drained, noise.data(), drained.size()));
    c.Check("sticky after drain", Flags(1, 1, 0));
    vosk_bridge_tap_disarm();
    c.Check("sticky after disarm", Flags(0, 1, 0));
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("next arm clears it", Flags(1, 0, 0));
    vosk_bridge_tap_disarm();
    return c.Done();
}

// Overwrites until the ring laps its reader, through the capture backends' call.
bool LapTheRing(const std::vector<float>& noise, bool watch_tap_flag) {
    const int before = g_results.ring_overflow_errors;
    for (int i = 0; i < 4096; ++i) {
        const float* chunk = noise.data() + (static_cast<size_t>(i) * kSeamChunk) % (noise.size() - kSeamChunk);
        if (vosk_bridge_test_write_unpaced(chunk, kSeamChunk) != static_cast<int>(kSeamChunk))
            return false;
        if (watch_tap_flag ? vosk_bridge_tap_ring_overflowed() == 1 : g_results.ring_overflow_errors > before)
            return true;
        if (!watch_tap_flag)
            DrainResults();
    }
    return false;
}

ordered_json RingOverflow() {
    Case c("ring overflow: main ring laps while armed");
    const std::vector<float> noise = Noise(1u << 20, 0x51u);

    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    const int errors_before = g_results.ring_overflow_errors;
    c.Check("lapped through the producer call", LapTheRing(noise, true));
    c.Check("ring overflow flag set", vosk_bridge_tap_ring_overflowed() == 1);
    c.Check("recognition thread still reports its own error", WaitForRingOverflowError(errors_before));
    c.Check("flag sticky after the ring's own flag was cleared", vosk_bridge_tap_ring_overflowed() == 1);
    vosk_bridge_stop();
    DrainTap();
    c.Check("sticky after drain", vosk_bridge_tap_ring_overflowed() == 1);
    vosk_bridge_tap_disarm();
    c.Check("sticky after disarm", vosk_bridge_tap_is_armed() == 0 && vosk_bridge_tap_ring_overflowed() == 1);
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("next arm clears it", Flags(1, 0, 0));
    vosk_bridge_tap_disarm();

    c.Check("start_push ok (disarmed)", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("lapped while disarmed", LapTheRing(noise, false));
    vosk_bridge_stop();
    DrainResults();
    c.Check("a lap while disarmed sets nothing", Flags(0, 0, 0));
    c.Check("nothing to drain", DrainTap().empty());
    c.report["ringOverflowErrorsSeen"] = g_results.ring_overflow_errors;
    return c.Done();
}

ordered_json DestroyAfterOverflow() {
    Case c("lifecycle: destroy while running clears samples and both flags");
    const std::vector<float> noise = Noise(1u << 20, 0x3du);
    c.Check("start_push ok", vosk_bridge_start_push() == VOSK_BRIDGE_OK);
    c.Check("arm ok", vosk_bridge_tap_arm() == VOSK_BRIDGE_OK);
    c.Check("lapped through the producer call", LapTheRing(noise, true));
    c.Check("push past the tap's capacity ok", Push(noise, 0, noise.size()));
    c.Check("both flags set before destroy", Flags(1, 1, 1));
    vosk_bridge_destroy();
    c.Check("destroy disarms and clears both flags", Flags(0, 0, 0));
    c.Check("destroy discards samples", DrainTap().empty());
    return c.Done();
}

int Usage() {
    std::fprintf(stderr, "usage: tap-check --model <dir> --fixtures <dir>\n");
    return 2;
}

int Fail(const std::string& message) {
    vosk_bridge_destroy();
    ordered_json out;
    out["error"] = message;
    std::printf("%s\n", out.dump(2).c_str());
    return 2;
}

}  // namespace

int main(int argc, char** argv) {
    std::string model;
    std::string fixtures_dir;
    for (int i = 1; i + 1 < argc; i += 2) {
        const std::string key = argv[i];
        if (key == "--model")
            model = argv[i + 1];
        else if (key == "--fixtures")
            fixtures_dir = argv[i + 1];
        else
            return Usage();
    }
    if (model.empty() || fixtures_dir.empty())
        return Usage();

    std::vector<std::filesystem::path> paths;
    std::error_code ec;
    for (const auto& entry : std::filesystem::directory_iterator(fixtures_dir, ec))
        if (entry.is_regular_file() && entry.path().extension() == ".wav")
            paths.push_back(entry.path());
    if (ec || paths.empty())
        return Fail("no .wav fixtures in " + fixtures_dir);
    std::sort(paths.begin(), paths.end());
    if (paths.size() < 4)
        return Fail("the lifecycle cases need at least 4 fixtures");

    std::vector<WavData> wavs(paths.size());
    for (size_t i = 0; i < paths.size(); ++i) {
        const std::string err = LoadWav(paths[i].string(), wavs[i]);
        if (!err.empty())
            return Fail(err);
    }

    if (vosk_bridge_init(model.c_str(), kDecoderRate, kGainDb) != VOSK_BRIDGE_OK)
        return Fail("vosk_bridge_init failed for model " + model);

    ordered_json cases = ordered_json::array();
    cases.push_back(Dormant(wavs[0].samples));
    cases.push_back(DestroyWhileArmed(wavs[0].samples));
    bool initialised = false;
    cases.push_back(ArmBeforeInit(model, wavs[1].samples, initialised));
    if (!initialised)
        return Fail("vosk_bridge_init failed on re-init for model " + model);
    cases.push_back(StartCapture());
    cases.push_back(ResetWhileArmed(wavs[2].samples, wavs[3].samples));
    cases.push_back(PartialWindow(wavs[1].samples));

    ordered_json fixtures = ordered_json::array();
    size_t fixtures_passed = 0;
    for (size_t i = 0; i < wavs.size(); ++i) {
        ordered_json r = Fixture(paths[i].filename().string(), wavs[i].samples);
        fixtures_passed += r["pass"].get<bool>() ? 1 : 0;
        fixtures.push_back(std::move(r));
    }

    uint32_t capacity = 0;
    cases.push_back(TapOverflow(capacity));
    cases.push_back(RingOverflow());

    cases.push_back(DestroyAfterOverflow());

    size_t cases_passed = 0;
    for (const auto& c : cases)
        cases_passed += c["pass"].get<bool>() ? 1 : 0;

    const bool pass = fixtures_passed == wavs.size() && cases_passed == cases.size();
    ordered_json report;
    report["tapCapacity"] = capacity;
    report["fixtures"] = {{"total", wavs.size()}, {"passed", fixtures_passed},
                          {"drainThread", "separate from the pushing thread"}};
    report["cases"] = {{"total", cases.size()}, {"passed", cases_passed}};
    report["pass"] = pass;
    report["caseResults"] = cases;
    report["fixtureResults"] = fixtures;
    std::printf("%s\n", report.dump(2).c_str());
    return pass ? 0 : 1;
}
