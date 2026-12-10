# Landing note - r17-pw-null-recognizer

## Why

Item `r17-partial-words-follow-up-1`. `vosk_bridge_set_grammar` and `EditorMicBackend.SetGrammar` freed the recognizer before building the new one. When libvosk refused the new grammar, the bridge or the Editor stayed initialised with a null recognizer, and the next start, reset or replay passed NULL to libvosk and crashed the app or the Editor.

## What changed

- `NativeBridge~/src/vosk_bridge.cpp`. `vosk_bridge_set_grammar` builds the new recognizer into a local and frees the old one only on success. `g_decoder_fed` resets only then, so word-time origins stay with the kept recognizer. `set_partial_words`, `reset` and `start_internal` return `NOT_INITIALISED` on a null recognizer.
- `Runtime/EditorMicBackend.cs`. `SetGrammar` does the same build-then-swap.
- `Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so`. Rebuilt. Its exports are unchanged.
- `NativeBridge~/harness/main.cpp`. After the real grammar, the harness sets `[1,2]`, expects `MODEL_LOAD_FAILED`, resets, and decodes every case under the kept grammar.
- `Tests~/Runtime/VoxrGrammarRefusedTests.cs`. A new PlayMode test of the Editor backend.
- `Planning~/host-run/full_check.py`, `Planning~/verification-recipe.md`. The Android toolchain paths now name Unity 6000.4.7f1, on the human's ruling.
- `CHANGELOG.md`, `Documentation~/native-bridge.md`, `Documentation~/api/speech-recogniser.md`. Each says a refused grammar keeps the old one.

## Scope and trade-offs

The fix is the one the human ruled in r17-pw-issues. For a moment two recognizers exist at once, and a grammar recognizer builds its own graph. The null guards can't be reached once the swap is fixed. They stay because the ruling named them. The public `SetGrammar` already refuses `[1,2]`-shaped grammars (#150), so through the public API a refusal still needs an internal libvosk failure. The tests reach each backend directly.

## What it could break

No caller can have relied on the old path, since a refused grammar crashed the next call. Peak memory rises by one recognizer during a successful swap. On device, the rebuilt `.so` is the first one built with the 6000.4.7f1 toolchain, though its compiler is the same build. It lands without a headset run. The human waived the held Quest check for this landing ("Waive it. Land it."), so the Quest's capture path, pause and resume, and the swap's memory peak are unproven on device until that run.

## How it was proven

- Trigger. A probe of the pinned libvosk 0.3.45 showed `vosk_recognizer_new_grm` returns NULL for `[1,2]` and `[["yes"]]`.
- Red first. On the unfixed bridge the harness logged the failed set_grammar, then segfaulted (exit 139). The red check is committed before the fix (a82b3b1).
- Green. On the fix the harness passed 52/52 (exit 0). The PlayMode test passed. The full check's Unity half passed with EditMode 242/242 and PlayMode 810/810, and samples and the meta check passed too.
- The Editor test's red was not run in Unity, because it would kill the Editor and leave the host for the human. `vosk_recognizer_reset(NULL)` on the Editor's `libvosk.dll` is an access violation.
- Native gates. The Unity 6000.3.7f1 install that the full check named is gone. On the human's ruling this branch re-points `full_check.py` and the recipe to 6000.4.7f1, which ships the same cmake 3.22.1 and ninja 1.10.2. Its NDK r27c's clang is the exact build (18.0.3, 12470979) that compiled the committed `.so`. The full check then ran whole, with both native gates. Its result is in the trail.
- Review. An independent opus reviewer, briefed from the item and the diff, returned APPROVE with no blocking findings. Its note that the #150 changelog entry still said both backends free first was fixed. Its other notes are old behaviour this diff leaves alone. The audio-error window races with a stopped recognition thread, and `GrammarManager` marks a refused grammar applied. A refused grammar may also leak a model reference inside libvosk, which the reviewer did not verify.

## Look-list

- Before the next release, on the Quest with the TestGround built from `main`, check mic capture, doff and don, and the Meta-button menu. Also check logcat for a new vosk-bridge error. This is the held check the human waived for this landing.

## Follow-ups

- `NativeBridge~/harness/README.md` (toolchain item 1 and the Build and Run command) and `Documentation~/native-bridge.md:62` still name the removed Unity 6000.3.7f1 install, so the harness README's build command fails as written.
