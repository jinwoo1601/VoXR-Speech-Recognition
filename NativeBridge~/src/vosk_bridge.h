#ifndef VOSK_BRIDGE_H
#define VOSK_BRIDGE_H

#include <stdint.h>

#if defined(_WIN32)
#if defined(vosk_bridge_EXPORTS)
#define VOSK_BRIDGE_EXPORT __declspec(dllexport)
#else
#define VOSK_BRIDGE_EXPORT __declspec(dllimport)
#endif
#else
#define VOSK_BRIDGE_EXPORT __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

enum VoskBridgeError {
    VOSK_BRIDGE_OK                        = 0,
    VOSK_BRIDGE_ERR_MODEL_LOAD_FAILED     = 1,
    VOSK_BRIDGE_ERR_AUDIO_DEVICE_UNAVAIL  = 2,
    VOSK_BRIDGE_ERR_PERMISSION_DENIED     = 3,
    VOSK_BRIDGE_ERR_RING_BUFFER_OVERFLOW  = 4,
    VOSK_BRIDGE_ERR_ALREADY_RUNNING       = 5,
    VOSK_BRIDGE_ERR_NOT_INITIALISED       = 6,
    VOSK_BRIDGE_ERR_ALREADY_INITIALISED   = 7,
    VOSK_BRIDGE_ERR_NOT_RUNNING           = 8,
};

// Heavyweight lifecycle (model load / teardown)
VOSK_BRIDGE_EXPORT int  vosk_bridge_init(const char* model_path, float sample_rate,
                                         float mic_gain_target_db);
VOSK_BRIDGE_EXPORT void vosk_bridge_destroy();

// Lightweight lifecycle (audio stream start / stop)
VOSK_BRIDGE_EXPORT int  vosk_bridge_start();
VOSK_BRIDGE_EXPORT void vosk_bridge_stop();
VOSK_BRIDGE_EXPORT int  vosk_bridge_reset();
VOSK_BRIDGE_EXPORT int  vosk_bridge_set_grammar(const char* grammar_json);

// Push-audio mode: the recognition thread runs without any capture backend;
// audio is supplied by the caller instead. Capture and push are mutually
// exclusive — a push-mode session never starts capture and vice versa.
// Starts like vosk_bridge_start(), same return codes.
VOSK_BRIDGE_EXPORT int vosk_bridge_start_push();

// Writes pre-DSP 48 kHz mono float samples into the recognition pipeline.
// Returns samples written (0..count): a short write means the ring is full —
// drain results, back off briefly, retry the remainder (unlike a capture
// backend, pushed audio is never overwritten on overflow). On misuse returns
// a NEGATIVE VoskBridgeError (-VOSK_BRIDGE_ERR_NOT_INITIALISED, or
// -VOSK_BRIDGE_ERR_NOT_RUNNING when not started in push mode).
// Call from one thread at a time (single-producer contract).
VOSK_BRIDGE_EXPORT int vosk_bridge_push_audio(const float* samples, uint32_t count);

// Rolling RMS of recent pre-DSP audio (linear, 0..1, ~300 ms window),
// updated by the recognition thread in either mode; 0 when not running
// (zeroed on start and stop). Safe to call at any lifecycle point.
VOSK_BRIDGE_EXPORT float vosk_bridge_get_input_level();

// Results (polled from C# Update loop)
VOSK_BRIDGE_EXPORT int         vosk_bridge_has_result();
VOSK_BRIDGE_EXPORT const char* vosk_bridge_get_result(int* out_is_final, int* out_length);

// Position of the result vosk_bridge_get_result last returned: the session's
// input samples (pre-DSP 48 kHz) consumed when it was queued, and its word-time
// origin (decoder samples fed before the session). Each non-null out-param is
// filled; both are 0 before any result.
VOSK_BRIDGE_EXPORT void    vosk_bridge_get_result_position(int64_t* out_consumed,
                                                           int64_t* out_origin);
// Input samples the recognition thread has consumed this session; held after
// vosk_bridge_stop until the next start.
VOSK_BRIDGE_EXPORT int64_t vosk_bridge_get_consumed(void);
VOSK_BRIDGE_EXPORT int vosk_bridge_get_frontend_stats(uint64_t* out_input_samples, uint64_t* out_output_samples,
                                                      uint64_t* out_digest, float* out_gain_db,
                                                      float* out_pre_rms, float* out_post_rms);

// Internal, for the bench and tests only: per-word start, end and conf on every
// partial (vosk_recognizer_set_partial_words). Off at init; kept across reset and
// set_grammar until set again; cleared by destroy. Partials are queued only when
// their "partial" text changes. vosk takes a words-on partial's text from its
// lagging lattice, so the delivered texts differ from the switch-off stream.
// Returns NOT_INITIALISED, ALREADY_RUNNING or OK.
VOSK_BRIDGE_EXPORT int vosk_bridge_set_partial_words(int enabled);

// Internal, for the bench only: when enabled, every partial-result call runs
// twice on the same decoder state, once with partial words off and once on
// (alternating which goes first), each timed; the call matching
// vosk_bridge_set_partial_words is the one queued. Off at init; cleared by
// destroy. Same return codes as vosk_bridge_set_partial_words.
VOSK_BRIDGE_EXPORT int vosk_bridge_set_partial_timing(int enabled);

// Moves up to capacity recorded call pairs, oldest first, into the two arrays
// (nanoseconds, off and on) and returns how many it moved.
VOSK_BRIDGE_EXPORT int vosk_bridge_take_partial_timings(int64_t* out_off_ns, int64_t* out_on_ns,
                                                        int capacity);

// Internal, for the R5 recorder only (adr-0016), not public API: the tap copies
// every chunk entering the ring buffer, captured or pushed, pre-DSP 48 kHz mono
// float, on the producer thread. Dormant unless armed: disarmed it costs one
// flag check and copies nothing. Armed it copies without a lock, an allocation
// or a blocking call. It holds 262144 samples (about 5.5 s); drain it often.
//
// Two sticky flags, each cleared only by the next arm. tap_overflowed: the tap
// filled undrained, so it took nothing more and what drains is a gapless prefix
// of the armed span. ring_overflowed: the ring buffer lapped its reader while
// armed, so recognition skipped audio near or inside the take; it is independent of the
// ring-overflow error result the recognition thread queues. Read both after
// the last drain. A take with either flag set is invalid.
//
// Lifecycle: the tap does not depend on the bridge's. Arm works in any state,
// before init included. init, start, start_push, stop and reset leave the armed
// state, the flags and undrained samples as they were (reset's restart discards
// the ring's unread samples, which the tap already holds). destroy, initialised
// or not, disarms the tap and discards its samples and flags. The tap is static
// storage: nothing is allocated or freed.
//
// Threads: arm, disarm and drain are the consumer's, called by one thread at a
// time, except that disarm may overlap a drain. destroy must not overlap a drain.

// Discards undrained samples, clears both flags, then arms. Returns OK.
VOSK_BRIDGE_EXPORT int  vosk_bridge_tap_arm(void);
// On return nothing more enters the tap. Undrained samples and the flags stay.
VOSK_BRIDGE_EXPORT void vosk_bridge_tap_disarm(void);
// Moves up to capacity samples, oldest first, into out and returns how many.
// Works armed or disarmed; 0 for a null out or capacity <= 0.
VOSK_BRIDGE_EXPORT int  vosk_bridge_tap_drain(float* out, int capacity);
VOSK_BRIDGE_EXPORT int  vosk_bridge_tap_is_armed(void);
VOSK_BRIDGE_EXPORT int  vosk_bridge_tap_overflowed(void);
VOSK_BRIDGE_EXPORT int  vosk_bridge_tap_ring_overflowed(void);

#if defined(VOSK_BRIDGE_TEST_SEAMS)
// Desktop test builds only (tap-check): writes count (<= the ring's capacity)
// samples through the capture backends' producer call, which overwrites the
// oldest unread samples on overflow instead of pacing like push_audio. Push
// mode only; -VOSK_BRIDGE_ERR_NOT_RUNNING otherwise.
VOSK_BRIDGE_EXPORT int vosk_bridge_test_write_unpaced(const float* samples, uint32_t count);
#endif

// Status
VOSK_BRIDGE_EXPORT int vosk_bridge_is_running();
VOSK_BRIDGE_EXPORT int vosk_bridge_is_initialised();
VOSK_BRIDGE_EXPORT int vosk_bridge_get_error(char* buf, int buf_size);

#ifdef __cplusplus
}
#endif

#endif // VOSK_BRIDGE_H
