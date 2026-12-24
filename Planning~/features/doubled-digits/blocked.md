# BLOCKED - doubled-digits

The build is at ready. The code, tests and docs are done and proven, the full check is green and the independent review accepted. One criterion waits for the human: the goal's Bound asks whether `NativeBridge~/harness/expectations.json` must follow this change. The build finds that it must. A re-pin is on the hold-list, so the build has not re-pinned and stops here.

## Why the pin must follow

- The pin's `grammar` is meant to be the verbatim output of `VoxrCommandParser.GenerateGrammarJson` over the demo grammar (its `_comment`, `NativeBridge~/harness/main.cpp:50`, `NativeBridge~/harness/README.md:93`).
- The demo grammar has NumberSequence slots (`Planning~/features/coverage-in-selection/ab-rig/demo-grammar.json` names `NumberSequence` twice). So after this change `GenerateGrammarJson` emits the ten entries "zero zero" to "nine nine".
- The pin holds none of them: `grep -c '"eight eight"' NativeBridge~/harness/expectations.json` gives 0.
- The A/B rig enforces equality. `Joined.GrammarPinGuard` (`ab-rig/Joined.cs:443`) and `Joined.AppliedGrammarGuard` (`:467`) throw `Stop(2, ...)` at the first entry where the generated or applied grammar differs from the pin. They are called from `Joined.cs:194` and `:357` (`--joined`), `Bench.cs:449`, `:464`, `:521`, `BenchConditions.cs:2252`, `BenchPaced.cs:339` and `BenchVoices.cs:859`. Every `joined.sh` or `bench.sh` run staged from a tree holding this change will stop with exit 2.
- This is inferred from the code, not run. Running the rig needs a desktop-harness dump, and this tree has no `NativeBridge~/vendor` provisioning.

## What the full check does not see

`Planning~/host-run/full_check.py` skips the native gates when no `NativeBridge~` path, confgen source or fixture is in the diff, and it stops on any diff to `expectations.json` (line 200). So the check is green with the pin stale, and would stop as a re-pin if the build touched it.

## What the human decides

1. Re-pin. Add the ten entries to the pin's `grammar` in ordinal order, or regenerate it, and re-run the desktop harness under it, since the bridge decodes its fixtures under that grammar and its `expectedFinals` may move. That is a re-baseline, reviewed as the harness README says.
2. Land without the re-pin. The rig's bench and joined modes then stop at the grammar guard until a later re-pin. The package, its tests and the full check are unaffected.

The branch `worktree-doubled-digits-we6pd8cj` is pushed and holds the change at ready. No pull request is open yet; the build opens one after the ruling.

## Evidence

- Full check green on af0eac1, which holds all the code and tests: EditMode 255/255, PlayMode 937/937, samples green, meta-check PASS; the three new tests each Passed. On 2ae5644 every step was green except the leftovers gate, red only because the trail row was uncommitted. The commit holding this write-up is checked again before the push, and the BLOCKED message to the main session gives that result.
- Independent review: ACCEPT, no blocking findings; it surfaced the rig guard.
