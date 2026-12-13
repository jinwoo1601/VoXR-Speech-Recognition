# r5-recorder-scene landing note

**Why.** The human runs the R5 pilot and later the campaign on a Quest. This adds the on-device half: a scene that prompts the phrases and records each take from the bridge's tap. It writes session folders the landed assembler accepts, plus a seeded speaker-split writer for the store.

**What changed.**
- `Planning~/features/r5-recorder-scene/recorder/` holds three assemblies. `R5Recorder.Core` is plain C# for the session state machine, the take WAVs, `log.jsonl` and `sha256.txt`. `R5Recorder` is the in-headset scene: the OpenXR camera, the world-space panel, Input System buttons, the tap, the game-audio loop and the pause cut. `R5Recorder.Editor` builds the scene and the APK.
- `recorder/compile/` builds the assemblies without Unity. `recorder/driver/` runs Core through whole sessions on the desktop. `recorder/README.md` has the human's steps.
- `Tests~/Fixtures/speakers.py` is the split writer.
- `Tests~/Fixtures/R5-STORE.md` gains the device folder, the pull and split commands, and the extra keys `atFloor` and `cut`.
- `Runtime/AssemblyInfo.cs` gains one `InternalsVisibleTo` line.
- After A15's first run on the Quest, the build turns on the Oculus Touch controller profile for Android, the app also treats the headset's user presence as leaving (a short doff never paused it), and the dead-mic floor is -100 dBFS (a quiet room peaks near -83).

**Scope.** No public API and no assembler change. The device build, the sessions and the on-device check (A15) are the human's.

**Trade-offs.**
- A take stays in memory until Keep or Redo, so a session folder is a valid store between takes. The cost is that Android killing the app during a review loses that one take.
- Finals are kept only during the take's lead, speech and tail, because the operator speaks during the review. A final later than the 1.0 s tail is dropped.
- The game-audio `start` is nominal (0 in practice). The clip restarts at the take's first sample, and output latency is not measured.
- The embedded prompt and grammar hashes are rechecked on the headset at start, not at build time.

**What it could break.** Nothing in the package's runtime: the change adds one grant line. Sessions pulled from two headsets could share an id, so the setup panel lets the operator raise the session number, and the README says when to.

**How it was proven.**
- `bash Planning~/features/r5-recorder-scene/prove.sh` exits 0 with PASS for A1 to A9, A11, A12 and A2.
- A1 compiles the four assemblies against binding 3's references with `0 Error(s)`. Without the grant it fails with CS0122.
- A3 assembles a 16-prompt driver session with exit 0 and exactly one `missing:` line, and `sha256sum -c` passes 17 of 17.
- An independent reviewer, briefed from the requirements and the diff, passed A8 (agent), A10, A12 (agent), A13, A14, the store contract and A2, with no blocking finding. Its small non-blocking fixes are in. They ignore the harmless AlreadyRunning error, start recognition only after the grammar is set, notice a cut only when one was written, and correct the README and R5-STORE.md wording.
- A15 passed on a Quest 3 on its second run (session S01-quiet-2): assemble exit 0, both overflow flags clear, live finals logged, the doff and the system menu each cut a take as interrupted and the prompt came back; the human confirmed the audio, the hidden decode and the re-presented prompt ("all three are yes").
- The full check runs on the pull request's head, the commit that carries the trail's report row.

**Look-list.** On the headset: whether the panel reads well at 1 m, the button mapping, and the recogniser-error line.

## Follow-ups

- An overflowed take never completes: once the tap overflows it takes no more samples, and `R5RecorderApp` reads the flags only when the take completes or the app leaves, so the take sits in Speaking or Tail until a doff or the system menu cuts it.
