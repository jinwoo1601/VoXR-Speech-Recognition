# r5-tap: BLOCKED, 2026-12-10

*Resolved 2026-12-12T01:57Z: the human passed A13 ("Souns i made. I was quiet for first 10 sec"); the trail's ruling row holds the run. The build went on to the landing.*

*Item 1 resolved 2026-12-10T23:57Z, on the human's words "Unity is free now". The build took in origin/main (cf20418), and the full check ran green on it: EditMode 255/255, PlayMode 934/934, native arm64, desktop 52/52, samples 7/7, and meta_check PASS. Only A13 is left. On the verdict the build re-runs the full check if `main` has moved, opens the PR and reports FINISHED. The text below is the write-up as it stood at the first stop.*

## At the first stop: ready but for two things only the human can give

Every criterion a Unity-free run or an agent can prove is proven on the tree at the trail's last row (`worktree-r5-tap`, pushed). The landing waits for two things.

1. **The standing stop: the full check needs the Unity Editor.** The human said it at G0 of r5-recorder, and the requirements' Scope repeats it: "The build stops right before any step that needs the Unity Editor open." The full check (`py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`) runs binding 1 through `host_run.py`, which drives Unity on the host. It has not run. On the human's word that the Editor is free, the build runs it on the landing tree.
2. **A13, held: the Quest check.** The steps are in `Planning~/features/r5-tap/probe/README.md`. Point the host at this tree, copy `probe/VoxrTapProbe/` into `D:\Workspace\VoXR TestGround\Assets\VoxrTapProbe\`, use the menu **VoXR > Testing > Build Tap Probe APK**, then install, run, speak for 20 s and `adb pull`. The verdict is three things:
   - the WAV plays your speech with no gap or glitch heard;
   - `tapOverflowed` and `ringOverflowed` are both `false` in the JSON;
   - `finals` holds what you said.

   The device build itself needs the Editor, so it falls under item 1's stop too.

On both, the build records the words as `ruling` rows, runs the full check on the landing tree, opens the PR and reports FINISHED.

## Evidence

| # | State | Evidence |
|---|---|---|
| A1 | Proven | `tap-check` exit 0: 52/52 fixtures, equal count and bytes, drained on a second thread |
| A2 | Proven | `tap-check`: the dormant and partial-window cases pass |
| A3 | Proven | `tap-check`: the tap-overflow case passes. The measured capacity is 262144 samples, at least 65536. The drain is a byte-equal prefix. The flag is sticky through drain and disarm, and the next arm clears it. |
| A4 | Proven (Run); review PASS | `tap-check`: the ring-overflow case laps the ring through `TappedRing::Write`. The recognition thread's own overflow error still arrives, and the tap's flag stays set after it. A lap while disarmed sets nothing. |
| A5 | Proven | `tap-check`: the five lifecycle cases pass (destroy while armed and running, arm before init and start with a drain after stop, capture-mode start and stop, reset while armed, and destroy of a running, armed session with both flags set) |
| A6 | Proven | binding 2b exit 0, 52/52; `expectations.json` is untouched |
| A7 | Proven | the arm64 build exits 0, and the committed `.so` `cmp`-equals its output |
| A8 | Proven | `llvm-nm -D --defined-only` lists all six bound exports; the test seam is absent |
| A9 | Proven (Run); review PASS | the `public` grep on `Runtime/` prints nothing |
| A10 | Proven: review PASS | the producer-side diff, judged against adr-0016 |
| A11 | Proven | binding 3: `Build succeeded`, `0 Error(s)`, 7 of 7 samples in the compile set |
| A12 | Proven (Run); review PASS | the probe compiles as three assemblies, and it fails CS0122 without the grant |
| A13 | Held | above |
| A14 | Proven: review PASS | `native-bridge.md`, `CHANGELOG.md` |

The commands and outputs are in the trail's `prove` rows. A mutated tap turned `tap-check` red, with 0 of 52 fixtures and 5 of 9 cases failing, so the check can fail. The independent review rejected a80f624 on a race in destroy's `Clear`. `e00fb37` fixes it, and the re-review gave VERDICT: ACCEPT.
