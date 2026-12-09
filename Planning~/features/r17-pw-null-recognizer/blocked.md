# Blocked - r17-pw-null-recognizer

The fix is built, reviewed and proven as far as this machine can prove it. The full check is green on 6c86066. One thing waits for the human, the held Quest check.

## The held Quest check (hold-list)

This is a native-bridge change, so the on-device Quest check is held. The rebuilt `Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so` (commit 861e20b) carries the fix. Its exports are identical to the shipped one (21 symbols), and the fix's log string is in it once. The full check's own arm64 build on 6c86066 is byte-identical to it.

What to check, on the Quest 3 with the TestGround built from this tree:

- Mic capture recognises commands.
- Doff and don, and the Meta-button menu, each resume recognition.
- logcat (`vosk-bridge:*`, `Unity:*`) shows no new bridge error.

The refused-grammar path itself can't be driven from the public API on device, because `SetGrammar` refuses those grammars before the bridge sees them. The desktop harness covers it on the same bridge source.

## The full check, resolved

The first round blocked also on the full check's native gates. They named the Unity 6000.3.7f1 install, which is gone. The human ruled "re-point full_check.py and the recipe to 6000.4.7f1 on this branch". The build did that in 6c86066. The full check on 6c86066 then passed whole, with EditMode 242/242, PlayMode 810/810, native arm64 built, native desktop 52/52, and samples green. `meta_check.py` passed too.

## What the human can say

- **The Quest check passed.** The build records the verdict as a ruling, re-runs the full check on the head, opens the pull request, and reports FINISHED.
- **The Quest check failed.** Say what failed. The build records it and works on the fix, or reports why it can't.
