# bench-ab-report — Architecture

Goal: `Planning~/features/bench-ab-report/requirements.md` (locked 2026-12-02). This doc names the builder's choices inside it; it never changes the goal.

## What this implements

A paired A/B over the desktop audio bench. `bench-ab.sh` runs `bench.sh` once per arm per repeat, interleaved, each run in its own `<out>/<arm>-r<k>/`. Every `--bench run` now also writes `cases.json` beside its `report.md`: the run's per-case results as data. A new verb, `--bench ab`, reads every run's `cases.json`, checks determinism, and writes `<out>/ab-report.md`. The statistics and the stop rule live in `BenchAb.cs` and are toy-checked under `--bench metrics-check`.

## Why each arm writes data and the comparison reads it

An arm's outcomes come from its own staged recogniser (`stage.sh <ref>` stages `Runtime/` from the arm's ref), so only that arm's build can score its dump. The comparison itself needs no recogniser, so it is a pure reader. Parsing `report.md` back was rejected: its tables are strings formatted for people, and the paced, conditioned and voiced sections each format differently. `cases.json` is written by every run, not only A/B runs, so `bench.sh` gains no flag; `report.md` is untouched (§2 In 11).

## The data shape: `cases.json`

One JSON object per run:

- `run`: the run's config as the report header states it — `stagedFrom` (lines), `profile`, `mode`, `gain`, `libvosk`, `modelConfSha12`, `grammar`, `tickRate`, `settings` (recogniser settings, key/value), `paced` (bool), `pace`, `condition`, `seed`, `voices`, `voicesStatus` (the `voices: baseline only — Kokoro not provisioned` line when it applies), `negativeSet` (true in a conditioned or voiced run, false in a clean run).
- `cases`: one record per scored clip:
  - `condition` (`clean` or a step id), `voice` (null for the TTS fixtures), `case` (clip name), `source`, `category`;
  - `negative` (bool): the clip is in the negative set (categories `negative-out-of-set`, `negative-near-miss`, `noise-only`, `game-audio-only`, or a voice's `Negatives` part);
  - `class`, `correct` (class is `correct-fire` or `correct-no-fire`), `fires` (fire count);
  - `audio`: `firstPartial`, `final`, `command`, each seconds from the end of the clip's last speech segment, or null when the stamp is absent or the clip has no speech;
  - in paced runs, `wall` and `compute` with the same three stages (null for none or unpaced), and `rtf` (the clip's measured-read ratio, null when undefined).

The block a record belongs to is the pair (`condition`, `voice`). The clean reference's 52 cases are the block (`clean`, null).

## The rules the comparison applies

| Question | Choice | Why |
|---|---|---|
| Which cases McNemar counts | A block's non-negative records; correct is `correct-fire` or `correct-no-fire` | SemAcc as §2 In 8 defines it; the silence case is correct-no-fire, so the clean block keeps all 52 cases |
| Which cases false fires count | A block's negative records, summed fires, per arm | adr-0007: apart from the positive set, never netted |
| False fires in a clean run | `not measured (no negative set in a clean run)`, guardrail (b) `not measured` | §2 In 8 |
| Final = endpoint stage | The clip's last non-empty final | design §3 table: vosk's endpoint is observable only as the final; the last one closes the utterance whose speech end is the offset's origin |
| Fast-mode figures across repeats | Repeat 1's, after the determinism self-check proves every repeat equal | §2 In 6 |
| Paired B − A | Per block and stage, over the non-negative clips whose command fires in both arms and that carry the stage's stamp in both, nearest-rank p50/p90/p99 with n | §2 In 9; the first build paired every clip stamped in both arms, and the independent review's blocking finding B1 narrowed it |
| Paced figures | Per arm, block and stage, over clips × repeats; RTF as p50/p90/p99 of per-clip ratios | §2 In 9; never a mean |
| Spread | Per arm, block and stage, min–max across repeats of each repeat's compute p50 | §2 In 9 |
| McNemar p | Exact binomial, two-sided: min(1, 2 · Σ_{i ≤ min(b,c)} C(b+c, i) / 2^(b+c)) | R6 :369 |
| Determinism | Every repeat's fast fields (`class`, `correct`, `fires`, `audio`) equal repeat 1's, per arm; else exit 4 naming arm, repeat and case | §2 In 6; 3 is a run's self-check exit, so 4 keeps them apart |

## The run order and the runs file

`bench-ab.sh` appends one line per run to `<out>/runs.tsv`: arm, repeat, start time (UTC ISO 8601), exit. On a non-zero exit it names the arm and repeat and exits with that code, writing no `ab-report.md`. After the last run it calls `--bench ab` from `<out>/A-r1/stage`, passing both arm strings, the shared flags and the runs file.

## A3's mutant

The intent `launch_weapon`, the expected intent of 11 of the 52 cases (the second most common, after `set_heading` at 14). The edit, on the throwaway local branch `ab-mutant`, guards the per-command event loop in `Runtime/Commands/VoxrCommandRecogniser.cs` (`OnCommandRecognised?.Invoke(_acceptedBuf[i])`) with `if (_acceptedBuf[i].Intent != "launch_weapon")`, so that intent is accepted but never fires. A3 measured b = 9, c = 0: 2 of the 11 cases were already wrong in arm A.

## As-built

- `cases.json` holds the fields above. `profile` and `mode` read `Automatic` and `Continuous` when not named, as the report header states. `seed` is a string, since it is a ulong. `voices` is the array of named ids or null. `wall`, `compute` and `rtf` appear only in paced runs, and are null for a clip that was not paced.
- `runs.tsv` opens with a header line. Each run's stdout goes to `<out>/<arm>-r<k>.log`; its stderr still shows.
- `--bench ab` also refuses with exit 2 when A and B scored different clips, or the same clip twice.
- Latency figures and guardrail (c) cover a block's non-negative clips only; negatives stay apart (adr-0007).
- A block with no negative clips, in a run that has a negative set, reads `not measured (no negative clips in this block)`. This is the (clean, TTS fixtures) block of a voiced run.
- The differing fields compare the seven resolved arm flags and the recorded config: staged from, recogniser settings, libvosk, modelConf sha and the recorded gain. A `--ref` change therefore lists `ref, staged from`.
- An empty arm string survives `dotnet run --` to the ab verb, and the report reads `none given — bench.sh's defaults` (measured).
