# Blocked - r17-pw-null-recognizer

The fix is built, reviewed and proven as far as this machine can prove it. Two things wait for the human.

## 1. The held Quest check (hold-list)

This is a native-bridge change, so the on-device Quest check is held. The rebuilt `Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so` (commit 861e20b) carries the fix. Its exports are identical to the shipped one (21 symbols), and the fix's log string is in it once.

What to check, on the Quest 3 with the TestGround built from this tree:

- Mic capture recognises commands.
- Doff and don, and the Meta-button menu, each resume recognition.
- logcat (`vosk-bridge:*`, `Unity:*`) shows no new bridge error.

The refused-grammar path itself can't be driven from the public API on device, because `SetGrammar` refuses those grammars before the bridge sees them. The desktop harness covers it on the same bridge source.

## 2. The full check's native gates can't run

`full_check.py` and the recipe call cmake, ninja and the NDK under `C:/Program Files/Unity/Hub/Editor/6000.3.7f1/`. That install is gone. The Hub folder holds only 6000.0.59f2 and 6000.4.7f1, and was last changed 2026-12-05. So the full check on this tree reads `native arm64: not green — build exit 127` and `native desktop: not green — build chain exit 2`. Its Unity half is green (EditMode 242/242, PlayMode 810/810), samples are green, and `meta_check.py` passes.

The same two commands, run by hand with the 6000.4.7f1 paths, are green:

- 2b desktop harness: exit 0, 52/52, with the new refused-grammar check.
- 2a arm64 build: exit 0, 0 warnings.

6000.4.7f1 ships the same cmake 3.22.1 and NDK r27c. Its clang is `Android (12470979, based on r522817c) clang version 18.0.3`, the exact build the committed `.so`'s `.comment` section names. So the swap changes only the path.

Re-pointing the check's toolchain changes the project's verification, which is the human's call. This build did not edit it.

## What the human can say

- **Re-point and land.** Rule that the build re-points `full_check.py` and the recipe from 6000.3.7f1 to 6000.4.7f1 in this branch, re-runs the full check, and, once the Quest check passes, opens the pull request.
- **Re-point separately.** Fix the toolchain path as its own work first. This build then takes in main, re-runs the full check, and opens the pull request after the Quest check.
- **Accept the hand-run gates.** Rule the hand-run 2a and 2b above as the native proof for this landing.

Every case also needs the Quest check's verdict.
