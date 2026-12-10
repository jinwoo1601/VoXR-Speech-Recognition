---
id: adr-0016
title: A dormant internal tap at the bridge's ring buffer over a second AudioRecord opened by the recorder
status: accepted
date: 2026-12-10
topic: r5-recorder
---

# A dormant internal tap at the bridge's ring buffer over a second AudioRecord opened by the recorder

## The fork

R6 asks for recordings made "on a Quest through the real capture path" (`Planning~/research/2026-09-05-next-level/research/R6-evaluation-methodology.md`, Tier 1, 1a), and no layer exposes the raw mic audio. On Quest the bridge captures through Java AudioRecord via JNI, AudioSource VOICE_RECOGNITION, 48000 Hz, mono, ENCODING_PCM_FLOAT (`NativeBridge~/src/audio_capture_audiorecord.cpp:67-85`), and writes each chunk to the ring buffer (`:201`). Push mode writes the same ring (`NativeBridge~/src/vosk_bridge.cpp:459-462`), and the ring feeds the front end, which feeds VOSK (`Documentation~/native-bridge.md:5`). AudioRecord is used because AAudio delivers silence on Quest 3 (`Documentation~/native-bridge.md:186-190`). The recorder cannot be built until it is settled where its audio comes from.

## Options considered

- **(A) A dormant internal tap in the bridge.** It copies each chunk as it enters the ring buffer, on the ring's producer side, so the pushed audio and the captured audio both pass through it. It is the exact device path, and recognition runs on the same audio. Push mode makes the tap testable on the desktop: push a WAV and compare the tap's output with the input byte for byte. It costs a native-bridge change, an arm64 .so rebuild, new internal exports bound only internally, and the human's on-device Quest check (hold-list in `CLAUDE.md`).
- **(B) The recorder opens its own Java AudioRecord with the same parameters.** The bridge is untouched and needs no native check. It is a copy of the path rather than the path, it can drift silently from the bridge's setup, and recognition cannot run during a take, since there is one capture client.

## The decision

(A), the native tap. The tap sits at the ring buffer's producer side and is dormant unless armed: when disarmed it costs one flag check and copies nothing. It is not public API; consumers get the code in the .so, dormant. The managed side drains the tap during a take. If the tap's own buffer or the main ring overflows during a take, that take is invalid and marked so, never silently gapped.

## Why the rejected options lost

- **(B) A second AudioRecord.** It is a copy of the capture path, not the path: it can drift silently from the bridge's setup, and it rules out a live decode during a take, since only one capture client can hold the mic. It would win if a native change could not be checked on device.

## Consequences

- The native bridge changes, and the arm64 .so is rebuilt.
- New internal exports are added and bound only internally; the public API does not change.
- Every consumer's .so carries the tap, dormant.
- The tap's on-device check is the human's, on the hold-list; the landing of the tap waits for that verdict.
- A take with a tap or ring overflow is invalid and marked so in the take log.
- Recognition runs during a take on the same audio the tap copies, which makes the live decode and its device-to-desktop agreement report possible.

## Status

Accepted on 2026-12-10 by the human's words, quoted: "Native tap (Recommended)".
