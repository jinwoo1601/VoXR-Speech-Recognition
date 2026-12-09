# Landing note: issue-208-bench-inputs

**Why.** A consumer project of VoXR (The Long Burn first) wants to measure a VoXR change on its own commands. The audio bench ran only the demo grammar compiled into the rig and the demo corpus. Its `--pin` reached only the rig, so a non-default pin gave a harness/rig mismatch. Issue #208.

**What changed.** All in `Planning~/features/coverage-in-selection/ab-rig/`:
- `GrammarFile.cs` is the rig's grammar loader for `--grammar-file <json>`. Its keys mirror `VoxrSlotAsset`/`VoxrCommandAsset`, order is kept, and bad input is refused in one line. Every parser-building mode uses it, `--sweep` included.
- `demo-grammar.json` is the demo grammar as such a file. `--check` holds it equal to the compiled grammar, field by field.
- `bench.sh` takes `--grammar`, `--manifest`, `--negatives`, `--fixtures` and `--fixtures-root`. The given `--pin` now reaches every harness pass and the named-configuration pin copy. A bad grammar is refused before confgen. `--voices` with a consumer input is refused.
- `bench-ab.sh` passes the five inputs to both arms as shared flags, and `ab-report.md` names each one given.
- `README.md` is the consumer how-to: grammar assets to JSON, the corpus and its speech truth rule, the pin via `--write-baseline`, and the `bench.sh` line.

**Scope and trade-offs.**
- The rig keeps its compiled demo grammar as the default, so a run with no new flags is byte-identical to main's.
- The loader refuses an empty pattern, an empty intent and a duplicate `slotName`. That is stricter than the assets.
- The ab verb's grammar option is `--grammar-path`, because the rig treats a bare `--grammar` as its print mode.
- No exporter, pin helper or `voices.py` flags were added. `--voices` stays on the demo set.

**What it could break.** bench.sh now hands the harness absolute `--fixtures`/`--manifest` paths, so the dump header's two path strings change. Nothing reads them. Scripts that grep bench.sh's old refusal text (`not a file: <path>`) see new wording.

**How it was proven.**
- A1 to A8 were run on the merged tree, 6ca6283 (`.scratch/208/final-merged.out`). For A1, main's rig and this one, staged at the same HEAD, gave byte-equal report.md and cases.json, fast and grid.
- A5's third clause was waived by the human ("Waive it. Land it", 2026-12-09). The bench's self-check refuses to write a report against a pin whose finals differ, so "harness exit 1 in the report" cannot hold. The harness's exit 1 naming the altered case, and the bench's stop naming it, are in `blocked.md`.
- A9 passed by an independent agent.
- The independent code review blocked once. Its findings were fixed and re-reviewed: ACCEPT.
- The full check was green on the pull request's head.
- The harness was built with the cmake 3.22.1 under Unity 6000.4.7f1 and passed 52/52 against the committed pin.

**Look-list.** `.scratch/208/final/moved/report.md` (a consumer-shaped run) and `.scratch/208/final/new-run/report.md` (a grammar with new words on its own pin).

## Follow-ups

- Command 3 in `Planning~/verification-recipe.md` and `NativeBridge~/harness/README.md` names `C:/Program Files/Unity/Hub/Editor/6000.3.7f1/.../cmake/3.22.1/bin/cmake.exe`, which is not installed on the host (6000.4.7f1 is), so Command 3 fails at its `ls -d` check.
