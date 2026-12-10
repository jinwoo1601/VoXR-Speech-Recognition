---
type: requirements
work: r5-tap
status: locked
locked: '2026-12-10, the human: "Lock it"'
sources:
  - Planning~/design-docs/r5-recorder/design.md (Backlog, row r5-tap)
  - Planning~/design-docs/r5-recorder/decisions/adr-0016-native-tap.md
  - 'requirements, 2026-12-10, the human: "Probe in r5-tap (Recommended)"'
  - 'G0 of r5-recorder, 2026-12-10, the human: "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open"'
---

# r5-tap requirements

## 1. Why

The R5 recorder (`Planning~/design-docs/r5-recorder/design.md`) needs each take to be the device's own capture. That means 48 kHz mono, pre-DSP, the exact audio the recogniser hears. A take must replay unchanged through the push-mode harness, the audio bench and the joined rig. No layer exposes the raw mic audio today.

adr-0016 settled the source: a dormant internal tap at the bridge's ring buffer, on its producer side. Captured audio (AudioRecord on Quest, `NativeBridge~/src/audio_capture_audiorecord.cpp:201`) and pushed audio (`NativeBridge~/src/vosk_bridge.cpp:459-462`) both pass through it. r5-tap builds that tap. The recorder scene (row r5-recorder-scene) consumes it.

It is for the recorder scene's builder now, and the human's pilot sessions after. Consumers of the package get the tap in the `.so`, dormant, and no new public API.

## 2. Scope

- In:
  - The tap in the native bridge, at the ring buffer's producer side.
  - Its internal C exports: arm, disarm, drain, armed state, and two overflow flags. One flag is the tap's own buffer overflow. The other is a main-ring overflow while armed.
  - Their internal managed bindings in `Runtime/Native/BridgeNative.cs`.
  - A desktop push-mode test executable, `tap-check`, built with the harness.
  - The rebuilt arm64 `libvosk-bridge.so`, committed to `Runtime/Plugins/Android/arm64-v8a/`.
  - A small device probe for the human's Quest check. The human ruled it, quoted in the trail: "Probe in r5-tap (Recommended)". It lives in a folder Unity does not import, with its own assembly granted internal access. The human copies it into the host `D:\Workspace\VoXR TestGround` for a device build.
  - Product docs: `Documentation~/native-bridge.md` and `CHANGELOG.md` [Unreleased].
- Out:
  - The recorder scene, its take log, WAV writing for takes, and the 16-bit quantisation and clamp count (r5-recorder-scene).
  - The prompt list, assembler, corpus manifest and agreement report (r5-assembler).
  - The device build, the adb pull and the Quest check itself (the human, hold-list).
  - Any public API.
- Depends on: none.
- The standing stop. The human said it at G0 of r5-recorder; the main session relayed it on 2026-12-10, and the trail repeats it. The build stops right before any step that needs the Unity Editor open. Those steps are `host_run.py`, the fast check and the full check (both drive Unity through `host_run.py`), and any device build. The builder runs every Unity-free proof: the desktop harness, `tap-check`, the arm64 build, the samples compile gate, the probe's out-of-band compile, and the export comparison. Then it stops at ready and reports. The full check on the landing tree runs only once the human says the Editor is free. The landing also waits for the held Quest criterion (A13).

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | With the tap armed in a push-mode session, the samples drained from the tap equal the samples pushed, byte for byte and in order. This holds for every WAV in `Tests~/Fixtures/audio/tts/` (52 files). Draining runs on a thread other than the pushing thread, while pushing runs. | Run: build the windows-x64 preset as binding 2b of `Planning~/verification-recipe.md` does, then `(cd NativeBridge~ && ./build-windows/bin/tap-check.exe --model vendor/overlaid/continuous-default --fixtures "../Tests~/Fixtures/audio/tts")`. It exits 0, and its JSON report shows 52/52 fixtures with equal sample counts and equal bytes. | no | design Backlog r5-tap; adr-0016 option (A) |
| A2 | Dormant when disarmed. Pushing with the tap never armed leaves nothing to drain. Arming, then disarming partway through a push, yields exactly the samples pushed between the arm and the disarm. | Run: the same `tap-check` command. Its report's dormant and partial-window cases pass. | no | adr-0016, The decision ("dormant unless armed: when disarmed it costs one flag check and copies nothing") |
| A3 | Tap overflow is never a silent gap. When the tap's own buffer fills because it is not drained, the tap-overflow flag reads set. It stays set until the next arm, which clears it. A drain with the flag clear is always gapless. The tap holds at least 65536 samples before it overflows (the main ring's capacity, `NativeBridge~/src/ring_buffer.h`; provisional). | Run: the same `tap-check` command. Its overflow case pushes past the tap's capacity without draining, and passes. Its report states the capacity. | no | adr-0016 ("If the tap's own buffer or the main ring overflows during a take, that take is invalid and marked so, never silently gapped") |
| A4 | A main-ring overflow while the tap is armed sets the tap's ring-overflow flag. The flag is sticky until the next arm. It is independent of the error the recognition thread already reports for that overflow (`vosk_bridge.cpp:247`, which clears the ring's own flag). | Run: the same `tap-check` command. Its ring-overflow case drives an overflow through the same code the bridge uses on overflow, not a copy of it, and passes. The independent reviewer in Done confirms the case drives that code. | no | adr-0016; design "Take files and the log" (tap and ring overflow flags per take) |
| A5 | Lifecycle is defined. Each of start, start_push, stop, reset and destroy leaves the tap in the state `vosk_bridge.h` documents for it. Arming before start, draining after stop, and destroy while armed neither crash nor leak. | Run: the same `tap-check` command. Its lifecycle cases pass. | no | adr-0016, The decision |
| A6 | Recognition is unchanged. The desktop harness still matches 52/52 fixture transcripts, and `NativeBridge~/harness/expectations.json` is not changed. | Run: binding 2b's command in `Planning~/verification-recipe.md` exits 0 and shows 52/52. And `git diff --name-only main...HEAD -- NativeBridge~/harness/expectations.json` prints nothing. | no | design Boundaries ("Takes. The capture backend, the front end and the decoder, all unchanged") |
| A7 | The arm64 `.so` is rebuilt, and the committed copy is the build's output. | Run: the arm64 block of binding 2a ("Building NativeBridge" in the recipe) exits 0. Then `cmp NativeBridge~/build/libvosk-bridge.so Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so` prints nothing. | no | design Backlog r5-tap; recipe binding 2c |
| A8 | Every new managed binding names an export the committed arm64 `.so` defines. | Run: `"/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/llvm-nm.exe" -D --defined-only Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so`. Every entry point added to `Runtime/Native/BridgeNative.cs` in `main...HEAD` is in its output. | no | adr-0016 Consequences ("New internal exports are added and bound only internally") |
| A9 | No public API changes. The new exports are marked internal in `vosk_bridge.h`. Their managed bindings are `internal`. No public C# type or member is added or changed. | Run: `git diff main...HEAD -- Runtime/ \| grep -E '^\+.*\bpublic\b'` prints nothing. Agent: the independent reviewer confirms from the diff that nothing reachable by a package consumer was added. | no | adr-0016 ("It is not public API") |
| A10 | The producer-side path stays real-time safe. Disarmed, it is one flag check and no copy. Armed, it copies without a lock, an allocation or a blocking call, on the high-priority capture thread. | Agent: an agent that did not write the code judges the producer-side diff in `NativeBridge~/src/` against adr-0016's decision. | no | adr-0016, The decision; `ring_buffer.h` ("It never blocks") |
| A11 | The `Samples~` compile gate is green with the changed `Runtime/`. It reads the host's `Library/ScriptAssemblies` and needs no Editor. | Run: binding 3 of the recipe (`dotnet build` of `SamplesCompile.csproj` from the listing under "### SamplesCompile.csproj"). It shows `Build succeeded` and `0 Error(s)`, with every `Samples~/**/*.cs` in the compile set. | no | recipe binding 3 |
| A12 | The device probe compiles without the Editor, and its use is written down. The steps say what the human copies into the host, how it is built to device, what it does, and the adb pull command. What it does: it arms the tap during a live capture session with the recogniser running, for a fixed span. It writes the drained audio as a 48 kHz mono WAV, and a JSON record of the sample count, both overflow flags and the live finals, under the app's persistent data path. | Run: an out-of-band `dotnet build` of the probe's sources with `Runtime/**/*.cs`, against binding 3's reference set, shows `Build succeeded` and `0 Error(s)`. Agent: the independent reviewer judges that the written steps let the human run A13 without asking. | no | the human's ruling, "Probe in r5-tap (Recommended)"; design "Where it runs" |
| A13 | On a Quest, with the probe built to device in the host `D:\Workspace\VoXR TestGround`: the pulled WAV is 48 kHz mono and plays the speaker's speech as captured, with no gap or glitch heard. Both overflow flags are clear for a normal span. The live finals show recognition ran during the tap. | Human: the project's Human check, on a Quest headset with the host built to device (mic capture and a native-bridge change). Reported deferred, never claimed. | yes | adr-0016 Consequences ("The tap's on-device check is the human's, on the hold-list; the landing of the tap waits for that verdict"); CLAUDE.md Hold-list |
| A14 | The product docs describe the tap as built. `Documentation~/native-bridge.md`, in its ABI Exports and Source Files sections, names the internal exports, the dormant behaviour, the two flags and their lifecycle. It says the tap is internal and absent from the Editor path. `CHANGELOG.md` [Unreleased] carries an entry. | Agent: an agent that did not write them judges the docs against the diff. | no | constitution rule 1 (product docs written with the work) |

Done also holds kernel rule 4's Done term.

The full check (`Planning~/host-run/full_check.py --base main`) runs on the landing tree only after the human says the Unity Editor is free, per the standing stop in Scope.

## 5. Open questions

The builder settles each of these by trying. None is a product call.

- The tap's buffer layout, its capacity above the 65536-sample floor, and the drain call's shape. A copy into a caller's buffer is expected; the builder settles it.
- How `tap-check` drives a main-ring overflow through the bridge's own code. A test-only seam compiled only into the desktop build is acceptable, if the reviewer in Done confirms it exercises the same code path.
- The probe's folder name and its fixed span.

None is left for the human.
