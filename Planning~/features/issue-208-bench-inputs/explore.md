# issue-208 bench inputs: explore notes (draft, nothing locked)

Recon of GitHub issue #208 ("Audio bench can't take a consumer project's grammar or corpus") on the tree at `3985519`. Paths are relative to the repo root; `ab-rig/` means `Planning~/features/coverage-in-selection/ab-rig/`.

## What is fixed in code, and what is already a flag

| Input | Where it's fixed | Already a flag? |
|---|---|---|
| Grammar (slots, commands, order) | `ab-rig/Program.cs` `Slots()` :27, `Commands()` :52, a transcription of `Tests~/Runtime/DemoGrammar.cs`. Every mode builds its parser from these, and `--bench <verb>` gets them through one hook, `BenchHook(args, grammarJson, slots, commands)` at :223. | No |
| Grammar guard | `Joined.GrammarPinGuard` (`Joined.cs`:443) compares `GenerateGrammarJson(Slots(), Commands(), …)` with the pin's `grammar`; `AppliedGrammarGuard` (:467) does the same for each case's applied grammar. This is generic: it passes for any grammar whose pin matches it. | n/a |
| Corpus manifest, negatives, fixtures root | `bench.sh`:96-98, :139 | The C# verbs already take `--manifest`, `--negatives`, `--fixtures-root` and `--pin` (`Bench.cs` usage lines :103-318). Only `bench.sh` fixes them. |
| Harness fixtures dir | `bench.sh`:160, :219 (`../Tests~/Fixtures/audio/tts`) | No |
| Pin | `bench.sh --pin` exists, but it reaches only the rig. The harness always runs on `harness/expectations.json` (:147), and the pin copy for a named configuration reads the committed pin too (:151). | Partly. **A `--pin` other than the default gives a harness/rig mismatch today.** |
| Voiced set | `Tests~/Fixtures/voices.py`:65-67, :316 read `audio/manifest.json` and `audio/negatives/manifest.json` beside the script | No (`generate.py` already takes `--manifest` / `--fixtures-root`) |
| `bench-ab.sh` / `BenchAb.cs` | `bench-ab.sh` passes its flags through to `bench.sh` (:112). `--pin` is an arm flag (:17; `BenchAb.cs`:503), so two arms with different pins hit the same harness-ignores-`--pin` gap. New corpus flags would be shared flags. | Passes through |
| `joined.sh` | `--manifest` / `--pin` are already overridable (:121-122) | Yes |

Demo-grammar literals elsewhere (`DocCheck.cs` 70, `BenchPartial.cs` 51, `Check.cs` 24, `JoinedRecogniser.cs` 14) are in self-checks and doc checks over toy worlds. They stay on the demo grammar and are out of scope.

Category handling is mostly generic. `pause-lead` and `ladder` are special-cased (voiced set, `--voice-pauses`). `clean` and `noise` are used in conditions and curves. A consumer corpus needs only the manifest schema (`file`, `speech`, `category`, `phrase`/`segments`, `expectedIntent`, `expectedSlots`).

## What a consumer needs to bench its own commands

1. **A grammar the rig can load.** Consumers write grammars as `VoxrSlotAsset` / `VoxrCommandAsset` / `VoxrCommandSetAsset` ScriptableObjects. A JSON that mirrors those fields keeps the shape the consumer already knows: slots with `slotName`, `slotType`, `values`, `aliases`, `minWords`, `maxWords`; commands with `intent`, `patterns` as space-separated strings, `allowPartialMatch`, `requiresConfirmation`; sets in order. Registration order is load-bearing (it is the final tie-break), so the JSON keeps order.
2. **A manifest, negatives and WAVs** in the corpus schema (`generate.py --manifest --fixtures-root` already renders TTS for any manifest).
3. **A pin.** Its `grammar` must equal `GenerateGrammarJson` over (1); its `cases[].expectedFinals` / `frontEndDigest` come from the harness's `--write-baseline`. Today that's a manual chain. TLB did it by codemod.

## Directions (for the human to pick from)

- **A. Grammar file.** `--grammar-file <json>` on the rig, replacing `Slots()`/`Commands()` at the one place they're built; the demo grammar stays the default. Option: commit the demo grammar as that JSON too, with a check that it equals `DemoGrammar.cs`, so both paths run the same loader.
- **B. `bench.sh` flags.** `--grammar`, `--manifest`, `--negatives`, `--fixtures`, and fix `--pin` so the harness and the pin copy use it. Default behaviour stays byte-identical.
- **C. `voices.py --manifest/--negatives`.** Only needed if a consumer wants `--voices`.
- **D. Pin bootstrap.** A helper (`bench.sh --write-pin`, or a small script) that writes a pin from (1) + (2): the grammar from the rig, then the harness's `--write-baseline`. Without it the consumer hand-builds the pin.
- **E. Editor exporter** (product code, `Editor/`): "Export grammar for bench" from a consumer's assets to the JSON in A. This would replace TLB's codemod, but it adds public surface.

Smallest useful cut: A + B (with the `--pin` fix). C, D and E can follow separately.
