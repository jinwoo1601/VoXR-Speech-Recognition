# The audio bench on your own grammar and corpus

`bench.sh` runs on VoXR's demo grammar and corpus unless told otherwise. To measure a VoXR change on your own commands, give it your grammar file, manifest, negatives, WAVs and pin. You don't need to edit any rig code. Run every command below from the VoXR tree's root in Git Bash, with the harness, confgen and model built as `bench.sh` requires (Command 3). Paths are relative to the tree's root or absolute.

## 1. The grammar file

The grammar file is one JSON object with `slots` and `commands`. Each entry's keys are the asset's fields, one to one. `demo-grammar.json` beside this file is the demo grammar in this form. Use it as the worked example.

| Key | Asset field | Required | When absent |
|---|---|---|---|
| `slots[]` | one `VoxrSlotAsset`, in the order you pass the slots to `Configure` | yes | |
| `slotName` | `slotName` | yes | |
| `slotType` | `slotType`, written `"Enumerated"` or `"NumberSequence"` | yes | |
| `values` | `values` | no | `[]` |
| `aliases` | `aliases`, each `{ "variant": "...", "canonical": "..." }` as `AliasEntry` | no | `[]` |
| `minWords`, `maxWords` | `minWords`, `maxWords` | no | `1`, `3` |
| `commands[]` | one `VoxrCommandAsset` | yes | |
| `intent` | `intent` | yes | |
| `patterns` | `patterns`, each a space-separated string (`{slot}`, `{?slot}`, `?word`) | yes | |
| `allowPartialMatch` | `allowPartialMatch` | no | `false` |
| `requiresConfirmation` | `requiresConfirmation` | no | `false` |

`VoxrCommandSetAsset` has no entry of its own. List the commands of each set the recogniser has active. Take the sets in the order you pass them to `SetActiveSets`, and each set's commands in its `commands` order, skipping a null entry. That is the order the parser sees, and order is its final tie-break. As in the assets, a `NumberSequence` slot ignores `values` and `aliases`, and an `Enumerated` slot ignores `minWords` and `maxWords`. The follow-up (confirm and cancel) words stay the recogniser's defaults.

The rig refuses an unknown key, a wrong type, an empty or repeated `slotName`, another `slotType`, a `NumberSequence` with `minWords` below 1 or `maxWords` below `minWords`, an empty `intent`, a command with no patterns, an empty pattern, and a pattern naming an undeclared slot. Each refusal is one line naming the file and the entry. Stage the rig once, then check your file:

```bash
env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/mine/rig recogniser
(cd .scratch/mine/rig && dotnet build -v q --nologo)
G="$(cygpath -am my/grammar.json)"
(cd .scratch/mine/rig && dotnet run --no-build -- --grammar --grammar-file "$G") > .scratch/mine/printed-grammar.json
```

The last line writes the grammar the harness decodes with, a JSON array, for the pin in section 3.

## 2. The corpus

The clips are WAVs, 48 kHz mono 16-bit PCM. The manifest is one JSON object, and `Tests~/Fixtures/audio/manifest.json` is the example. Its top-level keys, all required but `detector`:

- `voice`. A string naming the voice or speaker of the clips. The report prints it.
- `provenance`. A string saying where the clips come from.
- `cases`. An array with one entry per clip.
- `detector`. An object naming the speech detector that set the `speech` spans, with its parameters. The R5 corpus manifest carries it (`Tests~/Fixtures/R5-STORE.md`).

The reader refuses any other top-level key.

Each case has these keys:

- `file` (required). The WAV's path relative to `--fixtures-root`, with `/` separators. Its basename names the case and must be unique. The manifest and the pin must list the same cases.
- `expectedIntent` (required). Use `""` for a clip on which no command may fire.
- `expectedSlots` (required). An array of `{ "name": "...", "value": "..." }`, or `[]`.
- `speech` (required). The spoken spans, `[{ "start": n, "end": n }]`, in samples, `end` being one past a span's last sample. Spans are in order and do not overlap: `0 <= start < end`, and each `start` is at or after the previous span's `end`.
- `phrase` or `segments`. What is said: `phrase` a string, or `segments` an array of strings, one per span, for a clip with pauses. A clip with neither is a silent clip.
- `category` and `description` (optional). A `pause-lead` category also needs `firstWord`.
- `speaker`, `session` and `condition` (strings), `take` (an integer of 1 or more) and `reviewed` (a boolean), all optional. The R5 corpus manifest carries them on each case (`Tests~/Fixtures/R5-STORE.md`).
- The other keys the demo manifest carries, all optional and accepted: `peak`, `expectedTranscript`, `layer`, `gapSeconds`, `silenceSeconds`, `leadSilenceSeconds`, `noiseFloorDbfs`, `sealed` and `respell`. The reader refuses any other key.

Before it scores anything, the bench checks every case's `speech` against its WAV and refuses the run if one fails. A loud sample is one of magnitude 328 or more in 16-bit units, about -40 dBFS.

- A spoken clip has one span for a `phrase`, or one span per entry of a non-empty `segments`, which wins over `phrase`. Every span ends inside the clip. The last span's `end` is within 960 samples (20 ms) of the end of the clip's last loud sample, the check ignoring the clip's final 48000 samples (1 s). So end every clip with at least 1 s of silence after the speech, as the demo clips do.
- A silent clip has `"speech": []` and no loud sample anywhere.

Check a manifest before a run with the rig staged in section 1. This prints `ok` or `FAIL` and the numbers for each clip, and exits 2 on a failure:

```bash
R="$(cygpath -am my)"
(cd .scratch/mine/rig && dotnet run --no-build -- --bench truth-check --manifest "$R/manifest.json" --fixtures-root "$R")
```

The negatives file has the same schema, with `expectedIntent` `""` and `expectedSlots` `[]` on every case. Its `voice` is optional, its `file` paths are relative to `--fixtures-root` too, and it passes the same check. A negative's basename must differ from every case's, since `--condition` names its outputs by basename. Each negative is a spoken clip, a `phrase` and its one span, since `--condition` sets the noise against the speech. `bench.sh` reads the negatives only with `--condition`, and then falls back to the demo negatives when `--negatives` is not given, so pass yours with your `--manifest`.

## 3. The pin

The harness replays the pin. Every harness pass uses the pin given as `--pin`, and the rig's grammar guard refuses a pin whose `grammar` is not your grammar file's.

1. Copy `NativeBridge~/harness/expectations.json` to `.scratch/mine/pin.json`. Its `gain` and `libvosk` stay as they are.
2. Set its `grammar` to the array in `.scratch/mine/printed-grammar.json`.
3. Set its `cases` to one `{ "file": "<name>.wav" }` per WAV in your `--fixtures` directory. The harness refuses a WAV the pin does not list.
4. Have the harness write each case's `expectedFinals`, the front-end pins and `modelConf`:

```bash
W="$(cygpath -am my/audio/clips)" P="$(cygpath -am .scratch/mine/pin.json)"
(cd "NativeBridge~" && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default \
  --fixtures "$W" --manifest "$P" --write-baseline)
```

The harness runs from `NativeBridge~/`, so the paths are made absolute before the `cd`. `vendor/overlaid/continuous-default` is Command 3's confgen output, the configuration `bench.sh` decodes with by default. `NativeBridge~/harness/README.md`, "The baseline", describes what the harness writes.

## 4. The run

```bash
env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh" \
  --grammar my/grammar.json --manifest my/manifest.json --negatives my/negatives.json \
  --fixtures my/audio/clips --fixtures-root my --pin .scratch/mine/pin.json --out .scratch/mine/run
```

Each input defaults to the demo set's, as `bench.sh`'s header lists. The report lands in `<out>/report.md`. `bench-ab.sh` takes the same five inputs as shared flags, and `--pin` as an arm flag.

`--fixtures` is the one directory of WAVs the harness replays, and the pin's `file`s are basenames in it. `--fixtures-root` is where the manifest's `file` paths start. The demo uses root `Tests~/Fixtures`, fixtures `Tests~/Fixtures/audio/tts` and files `audio/tts/<name>.wav`, with the negatives in the sibling `audio/negatives/`. So two flags are needed.

If all your clips sit in one directory, name it in both flags and write each `file` as the bare basename. Keep negatives in a subdirectory, such as `negatives/<name>.wav`. The harness reads only the top level of `--fixtures`.

## What stays on the demo set

- `--voices` stays on the demo corpus. `voices.py` renders the demo manifest and negatives only, so `bench.sh` and `bench-ab.sh` refuse `--voices` beside `--grammar`, `--manifest`, `--negatives`, `--fixtures` or `--fixtures-root`.
- The rig's self-checks check the demo grammar. These are `--check`, `--doccheck` and the `--bench` check verbs. Run them without `--grammar-file`.
