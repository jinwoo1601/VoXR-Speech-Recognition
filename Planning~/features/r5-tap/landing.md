# r5-tap landing note

**Why.** The R5 recorder needs each take to be the device's own capture: 48 kHz mono, pre-DSP, the audio the recogniser hears. adr-0016 put a dormant internal tap at the ring buffer's producer side. This builds it, for the recorder scene's builder and the human's pilot sessions. Package consumers get it in the `.so`, dormant, with no new public API.

**What changed.**
- `NativeBridge~/src/tap.h` is new. `Tap` is an SPSC float buffer of 262144 samples, with sticky tap-overflow and ring-overflow flags. `TappedRing` is the one producer call that AudioRecord, AAudio, `push_audio` and the desktop seam write through.
- Six internal exports, `vosk_bridge_tap_arm`, `_disarm`, `_drain`, `_is_armed`, `_overflowed` and `_ring_overflowed`, documented in `vosk_bridge.h`. They are bound `internal` in `BridgeNative`. The arm64 `.so` is rebuilt.
- `RingBuffer::Write` returns whether it lapped the reader, and `Available` loads the read position with acquire.
- `tap-check` is new (`harness/tap_check.cpp`). So is `vosk_bridge_test_write_unpaced`, which exists only in the desktop build.
- The device probe is at `Planning~/features/r5-tap/probe/`, with its README and an out-of-band compile. `Runtime/AssemblyInfo.cs` grants it internal access.
- `Documentation~/native-bridge.md` and `CHANGELOG.md` [Unreleased] are updated.

**Scope.** The tap and its proof only. The recorder scene, takes, 16-bit WAVs and the assembler stay in their own rows (r5-recorder-scene, r5-assembler).

**Trade-offs.** The re-review notes that tap-check checks destroy's result, not the race itself: in push mode no second producer runs during destroy. The fix rests on review of the armed/busy handshake.

- The capacity is 2^18 samples, about 5.5 s, as 1 MB of static storage that stays untouched until armed. A consumer stalled longer than that gets an invalid take, never a gap.
- On a full tap the tap stops taking until the next arm, so the drained audio is always a gapless prefix.
- `Disarm` yields until a producer mid-copy leaves `Write`. The wait is consumer-side and bounded by one chunk's copy. The producer pays one relaxed load when disarmed. Armed, it pays two seq_cst operations and a store per chunk.
- The tap ignores the bridge's lifecycle except destroy, which clears it. A take may span `reset`.
- The probe writes 32-bit float WAVs, so nothing is quantised.
- The probe's three csprojs are force-added past the repo's `*.csproj` ignore, as `confgen.csproj` is.

**What it could break.** Every capture chunk now goes through `TappedRing::Write`. On a Quest 3 the probe drained 960000 samples in 20.003 s, with both flags clear and recognition running (A13). On the desktop, recognition is unchanged, 52/52 (A6).

**How it was proven.**
- A1 to A5: `tap-check` exits 0, with 52/52 fixtures byte-equal while another thread drains, 9/9 cases, and a measured capacity of 262144. Two mutated taps went red: 0 of 52 fixtures and 5 of 9 cases failed, and a `Clear` that kept the ring flag failed the destroy case.
- A6: the harness passes 52/52.
- A7 and A8: `cmp` of the build output and the committed `.so` is silent, and `llvm-nm` lists the six exports and no test seam.
- A9: the grep prints nothing.
- A11: binding 3 is green, with 7 of 7 samples compiled.
- A12: the probe compiles as three assemblies. It fails CS0122 without its `InternalsVisibleTo` line.
- The independent review rejected a80f624 on one race: destroy's `Clear` armed the tap for a moment. `e00fb37` fixes it, and the re-review accepts it. It also judged A4, A9, A10, A12 and A14 PASS.
- A13: the human ran the probe on a Quest 3. The take had 47993.8 samples/s, both flags were false, and the final was "hello my name is julie". The human ruled the transients at 14.47 s their own and the quiet opening their wait: "Souns i made. I was quiet for first 10 sec".
- The full check: green on cf20418 earlier. It runs again on this PR's head after the unity-slot merge, as the trail's report row says.

**Look-list.** The probe's take is kept out of git at `.scratch/r5-tap-probe/voxr-tap-probe/20261212-015221.wav` in this tree, for a second listen. The host is back at rest: the probe, its APK and the manifest change are gone.

## Follow-ups

- None.
