---
type: requirements
work: issue-208-bench-inputs
status: draft
locked: <set at G1: the date and the human's word, quoted>
sources:
  - GitHub issue #208 (https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/208)
  - the human's words in Planning~/features/issue-208-bench-inputs/trail.md: "A+B" (2026-12-09), choosing directions A and B of Planning~/features/issue-208-bench-inputs/explore.md
---

# issue-208 bench inputs requirements

## 1. Why

This work is for a consumer project of VoXR that wants to measure a VoXR change on its own commands. The Long Burn raised it first, benching on VoXR main `c800592`.

Today the audio bench (`Planning~/features/coverage-in-selection/ab-rig/`, driven by `bench.sh`) runs only VoXR's demo grammar and corpus. The grammar is compiled into the rig: `Program.cs` `Slots()` and `Commands()` are a transcription of `Tests~/Runtime/DemoGrammar.cs`. `bench.sh` fixes the manifest, negatives, fixtures and harness pin paths. The Long Burn needed a codemod and a patched copy of the rig to bench its own grammar.

Recon (`explore.md`) found one more gap. `bench.sh --pin` exists, but it reaches only the rig. The harness always runs on the committed `NativeBridge~/harness/expectations.json` (`bench.sh` :147), and the pin copy for a named configuration reads the committed pin too (:151). So a `--pin` other than the default, an arm's `--pin` in `bench-ab.sh` included, gives a harness/rig mismatch.

After this work a consumer passes its grammar, corpus and pin to `bench.sh` and runs the bench without editing rig code. The issue's Expected: "The grammar, manifest, negatives and pin can be passed in, for example a grammar JSON or `--manifest` / `--negatives` / `--fixtures` flags, so that a consumer project can measure a VoXR change on its own commands."

## 2. Scope

- In:
  1. A grammar file the rig reads (direction A). It is a JSON file whose fields mirror the assets a consumer already writes. Slots, in order, each with `slotName`, `slotType` (`Enumerated` or `NumberSequence`), `values`, `aliases` (a list of `{variant, canonical}`), `minWords` and `maxWords`, as `VoxrSlotAsset`. Commands, in registration order, each with `intent`, `patterns` (each a space-separated string, as `VoxrCommandAsset.patterns`), `allowPartialMatch` and `requiresConfirmation`, as `VoxrCommandAsset`. Order is kept because registration order is the parser's final selection tie-break. Every rig mode that builds a parser or prints the grammar uses the file when one is given, and the compiled demo grammar otherwise. The follow-up (confirm/cancel) words stay the defaults, as in the shipped recogniser's grammar.
  2. The demo grammar, committed as such a file beside the rig, as the worked example for consumers.
  3. `bench.sh` flags (direction B): `--grammar <json>`, `--manifest <json>`, `--negatives <json>`, `--fixtures <dir>` (the WAVs the harness replays, which the pin's basenames resolve against) and `--fixtures-root <dir>` (the directory the manifest's `file` paths are relative to). Each defaults to today's value, so a run with none of them is unchanged.
  4. The `--pin` fix. The pin `bench.sh` is given is the pin the harness replays in every harness pass (the plain, paced and matched passes), and the pin the named-configuration pin copy is made from.
  5. `bench-ab.sh` passes the new flags through to both arms as shared flags. `--pin` stays an arm flag, and now reaches each arm's harness.
  6. A short how-to beside the rig for a consumer: from its grammar assets to the grammar JSON; from its corpus to a manifest and negatives; the pin, its `grammar` from the rig's `--grammar` print over the grammar file and its expected finals from the harness's `--write-baseline`; and the `bench.sh` line.
- Out:
  - An Editor exporter from a consumer's ScriptableObject assets to the grammar JSON (direction E). It is new public surface and was not chosen; a later item if the human asks.
  - A pin-writing helper (direction D) and `voices.py --manifest/--negatives` (direction C). Neither was chosen; each is a later item if the human asks. So `--voices` stays on the demo corpus.
  - The demo-grammar literals in the rig's self-checks and doc checks (`DocCheck.cs`, `BenchPartial.cs`, `Check.cs`, `JoinedRecogniser.cs`). They check toy worlds and stay on the demo grammar.
  - Any re-pin of the committed `NativeBridge~/harness/expectations.json`, which is on the project's hold-list. Every pin this work writes lies under `.scratch/`.
- Depends on: none.

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash, with the harness, confgen and model provisioned as `bench.sh` requires. `BENCH` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`; `AB` for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench-ab.sh"`. `RIG` is a rig staged with `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/208/rig recogniser` and built, run as `(cd .scratch/208/rig && dotnet run --no-build -- …)`. `G` is the committed demo grammar file. The rig's flag for the grammar file is written `--grammar-file` below; its name is the builder's to settle (§5).

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Single runs are unchanged. | Run: `BENCH --out .scratch/208/base-fast` and `BENCH --condition grid --seed 7 --out .scratch/208/base-grid`, in this tree and in a `git worktree` of `main`. Each pair of `report.md` files, and each pair of `cases.json` files, `cmp` equal once the line beginning `Staged from:` is dropped from both reports. | no | §2 In 3 |
| A2 | The demo grammar file is the demo grammar. | Run: `RIG --grammar` and `RIG --grammar --grammar-file <G>` print byte-identical output, and that output equals the committed pin's `grammar` as `GenerateGrammarJson` prints it, so the existing grammar guard passes. `BENCH --grammar <G> --out .scratch/208/g-fast` gives a `report.md` and a `cases.json` that `cmp` equal to A1's `base-fast` ones once `Staged from:` is dropped. | no | §2 In 1–2 |
| A3 | Every input is read from where it is named. | Run: copy `Tests~/Fixtures/audio/` to `.scratch/208/corpus/audio/`, the committed pin to `.scratch/208/corpus/pin.json` and `G` to `.scratch/208/corpus/grammar.json`. In the copies only, rename intent `cease_fire` to `hold_fire` in the grammar and in every manifest `expectedIntent`. Then `BENCH --grammar .scratch/208/corpus/grammar.json --manifest .scratch/208/corpus/audio/manifest.json --negatives .scratch/208/corpus/audio/negatives/manifest.json --fixtures .scratch/208/corpus/audio/tts --fixtures-root .scratch/208/corpus --pin .scratch/208/corpus/pin.json --out .scratch/208/moved` exits 0. Its `report.md` differs from A1's `base-fast` only on the `Staged from:` line, on lines naming input paths, and where `cease_fire` reads as `hold_fire`. The header of its `dump.jsonl` names the moved pin and fixtures. | no | §2 In 1, 3, 4 |
| A4 | A grammar with new words runs on its own pin, and a mismatched pin is refused. | Run: copy `G` to `.scratch/208/new/grammar.json` and add one command whose patterns hold a word not in the demo grammar, for example intent `hold_position` with pattern `hold position`. `BENCH --grammar .scratch/208/new/grammar.json --out .scratch/208/new/refused` exits 2, with the grammar guard naming the first differing entry. Then write `.scratch/208/new/pin.json`: the committed pin with `grammar` set to the output of `RIG --grammar --grammar-file .scratch/208/new/grammar.json`, and its expected finals re-written by the harness's `--write-baseline` over the demo fixtures with that pin. `BENCH --grammar .scratch/208/new/grammar.json --pin .scratch/208/new/pin.json --out .scratch/208/new/run` exits 0 with a report, and the `grammar` in its `dump.jsonl` header equals the new pin's `grammar`. `git diff --exit-code -- NativeBridge~/harness/expectations.json` exits 0. | no | §2 In 1, 4; issue #208 |
| A5 | The given pin reaches every harness pass. | Run: `BENCH --pin .scratch/208/corpus/pin.json --paced --out .scratch/208/pin-paced`; the headers of `dump.jsonl`, `matched.jsonl` and `paced.jsonl` each name that pin. `BENCH --pin .scratch/208/corpus/pin.json --profile Responsive --gain -12 --out .scratch/208/pin-named`; its `harness-pin.json` equals that pin with only `modelConf` and `gain` changed. Then copy the committed pin with one case's `expectedFinals` altered; `BENCH --pin <that copy> --out .scratch/208/pin-mut` reports that case as a harness mismatch (harness exit 1 in the report), and its `harness.json` names the altered case. | no | §2 In 4; recon (explore.md) |
| A6 | The A/B carries the new flags. | Run: `AB --a "--pin .scratch/208/corpus/pin.json" --b "--pin .scratch/208/corpus/pin.json" --grammar .scratch/208/corpus/grammar.json --manifest .scratch/208/corpus/audio/manifest.json --negatives .scratch/208/corpus/audio/negatives/manifest.json --fixtures .scratch/208/corpus/audio/tts --fixtures-root .scratch/208/corpus --out .scratch/208/ab` exits 0, and its `ab-report.md` shows `A and B identical (A/A run)` with b = 0 and c = 0. `AB --a "" --b "--pin .scratch/208/new/pin.json" --grammar .scratch/208/new/grammar.json --out .scratch/208/ab-guard` refuses or fails arm A at the grammar guard, naming arm A. | no | §2 In 5 |
| A7 | Bad input is refused. | Run, each exiting 2 with a one-line reason naming the input: `BENCH --grammar` given a missing file; a grammar file that is not JSON; a slot with an unknown `slotType`; a `NumberSequence` slot with `minWords` 0; a pattern naming an undeclared slot; a command with no patterns; a flag given twice (`BENCH --manifest a --manifest b`); `BENCH --fixtures` given a missing directory. | no | §2 In 1, 3 |
| A8 | The rig's self-checks still pass, and the loader has its own. | Run: `RIG --check`, `RIG --doccheck`, and the `--bench` self-check verbs `metrics-check`, `condition-check`, `voice-check` and `partial-check`, each with the arguments its usage line requires, each exit 0. The loader's known-value checks are among them and pass: each field of the JSON mapped, order kept, and every A7 refusal. | no | §2 In 1 |
| A9 | A consumer can follow it. | Agent: an agent that did not write the code reads the how-to, `bench.sh`'s header and usage, and `G`, as a consumer with its own `VoxrSlotAsset`/`VoxrCommandAsset`/`VoxrCommandSetAsset` grammar, a corpus of WAVs and a manifest. It names any step it could not carry out without reading rig code, any JSON field that does not map one-to-one to an asset field, and any place the how-to contradicts §2. Pass: none named. | no | §2 In 6; issue #208 |

Done also holds kernel rule 4's Done term.

## 5. Open questions

The builder settles each by trying.

- The rig's flag name for the grammar file, and whether `bench.sh` passes the file to each `dotnet run` or stages it.
- Whether `--fixtures` and `--fixtures-root` can be one flag for a consumer whose clips all sit in one directory. If so, both flags stay, and the how-to documents the one-directory case.
- Where the how-to lives: a README beside the rig, or `bench.sh`'s header.
