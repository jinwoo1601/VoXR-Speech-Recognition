---
type: findings
work: r17-partial-words
requirements: Planning~/features/r17-partial-words/requirements.md
---

# r17-partial-words findings

**TTS-only, provisional.** Every figure here comes from synthetic speech (adr-0008). A TTS number can stop a change, never prove it. No human (R5) audio exists yet.

**Gated, on the words-on stream.** This is the gated rerun adr-0009 names: eager condition 7, the confidence gate, ran at minConfidence 0.40. Per adr-0009, R17 is killed if any group's gated wrong-fire rate is above ~1 %. Every partial judged here, gated and ungated alike, is vosk 0.3.45's words-on partial (the human's ruling of 2026-12-04, option 1). **The words-on stream lags the words-off one.** Its text comes from the lattice, which trails the best path the words-off stream reads. So it delivers fewer non-empty partials, and they come later. Beside each run's rates, the stream table gives each group's non-empty partials judged with the switch off and with it on.

This page rules nothing. It neither declares R17 dead nor alive, picks no stability setting T, and claims no gain proven. The kill verdict and the choice of T are the human's.

## The runs

Each figure below comes from the `partial-probe.md` of the run named over its table. Two scripts printed them:

- The per-run tables were printed by `python3 "Planning~/features/r17-partial-words/findings_tables.py" .scratch/r17-partial-words`, which copies the cells of each report's `## Gated truth — <group>`, `## Truth — <group>`, `## Groups` and `## Decoder cost, host-only` tables. It computes nothing but each rate's resolution, 100/b.
- The stream and time-base figures are the output of `python3 "Planning~/features/r17-partial-words/partial_words_check.py" .scratch/r17-partial-words/base .scratch/r17-partial-words/clean .scratch/r17-partial-words/grid .scratch/r17-partial-words/voices .scratch/r17-partial-words/paced`, which exited 0.

All eight runs were staged from `worktree at 2945fd0` and run from the tree's root in Git Bash, where `BENCH` is `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`.

| Run | Command | Report |
|---|---|---|
| clean | `BENCH --buffer eager --window 2 --partial-probe --partial-words --out .scratch/r17-partial-words/clean` | `.scratch/r17-partial-words/clean/partial-probe.md` |
| grid | `BENCH --buffer eager --window 2 --condition grid --seed 7 --partial-probe --partial-words --out .scratch/r17-partial-words/grid` | `.scratch/r17-partial-words/grid/partial-probe.md` |
| voices | `BENCH --buffer eager --window 2 --voices all --partial-probe --partial-words --out .scratch/r17-partial-words/voices` | `.scratch/r17-partial-words/voices/partial-probe.md` |
| paced | `BENCH --buffer eager --window 2 --paced --partial-probe --partial-words --out .scratch/r17-partial-words/paced` | `.scratch/r17-partial-words/paced/partial-probe.md` |
| base (switch off) | `BENCH --buffer eager --window 2 --partial-probe --out .scratch/r17-partial-words/base` | `.scratch/r17-partial-words/base/partial-probe.md` |
| grid-off | the grid command without `--partial-words`, `--out .scratch/r17-partial-words/grid-off` | `.scratch/r17-partial-words/grid-off/partial-probe.md` |
| voices-off | the voices command without `--partial-words`, `--out .scratch/r17-partial-words/voices-off` | `.scratch/r17-partial-words/voices-off/partial-probe.md` |
| paced-off | the paced command without `--partial-words`, `--out .scratch/r17-partial-words/paced-off` | `.scratch/r17-partial-words/paced-off/partial-probe.md` |

All 12 Kokoro voices were present: the voices report says `voices: 12/12 named voices present, 372 clips written to voice/`.

**The switch-off runs reproduce phase 1.** `python3 "Planning~/features/r17-partial-words/reproduce.py" .scratch/r17-partial-words` lays out base, grid-off, voices-off and paced-off with r17-rescore's own `truth_tables.py`. It compares every cell with r17-rescore's findings and printed `findings cells 630, compared 630, 0 mismatches`.

**How to read a cell.** These definitions are r17-rescore's.

- Truth is the clip's manifest case: its expected intent and slots.
- A would-be fire is right when `JoinedScorer.Classify` would class it `correct-fire`. Otherwise it is wrong.
- A wrong-fire rate `a/b (x %), p phr` is wrong ÷ positive clips with a would-be fire, with `p` distinct phrases in that denominator.
- `0/0 (no would-be fire)` means no clip passed the setting, so the rate is undefined.
- Negative clips' would-be fires are counted apart.
- A rescue is a right would-be fire where the final fired nothing or a command that is not the truth. It is shown out of the right would-be fires.
- The truth gain is the final's command event minus the would-be fire, in audio time.

Gated sits beside ungated. Rates, rescues and gains sit side by side, never netted. No figure pools conditions, voices or the paced pass.

## What the gated runs show

Each group is read on its own; this lists where the groups stand, it does not pool them.

- **Gated against ungated.** In every one of the 150 rate rows, the gated cell equals the ungated cell, rate and negative fires alike. So do the wrong-fires-the-final-got-right, rescue and gain cells.
- **Gated wrong fires.** None. Every gated rate with a would-be fire reads 0/b. No group reads above ~1 % gated. The resolution below bounds what that 0 can say.
- **Undefined rates.** 111 of the 150 gated rate cells are `0/0 (no would-be fire)`. That covers every k=2 and k=3 cell, and every setting in condition clean, the s1.0 and s1.1 conditions and eight voices.
- **Negative clips.** No negative clip drew a would-be fire, gated or ungated, in any run.
- **Rescues.** None, gated or ungated, in any run.
- **Gains.** Gains exist only where a would-be fire exists. At k=1 the p50 truth gain is +0.261 s in each run's clean group (n=1), +0.242 s in paced 20 ms (n=1) and +0.267 s in the conditions and voices with a fire, except voice bf_isabella at +2.267 s (n=1). Every n is 1 to 3. No gain is claimed proven.
- **The lag.** With the switch on, the clean group judged 42 non-empty partials against 229 with it off. The paced 20 ms group judged 42 against 229. Condition clean judged 12 against 47. Each other condition and voice group judged between 9 and 36 on, against 89 to 121 off. The stream table under each run gives every group's pair. Against r17-rescore's switch-off denominators, for example the clean group's 0/36 (15 phr) at k=1, the words-on stream leaves the clean group 0/1 (1 phr).

## The stream, both switches

From the A2 script's output above, for the 52 harness clips (base against clean):

- `A2: 42 non-empty partials checked, 0 failures`: each non-empty words-on partial carries words that join to its text.
- `A3: 52 clips compared; partial-text sequences differing: 51 of 52`
- `A3: non-empty partials delivered: off 229, on 42`
- `A3: finals: 0 differences`

## Time base

The A2 script's output gives, per dump, |a partial word's start − the final's start for the same word|:

| Dump | p50 | p90 | max | n |
|---|---|---|---|---|
| clean/dump.jsonl | 0.000 s | 0.000 s | 0.000 s | 123 |
| grid/dump.jsonl | 0.000 s | 0.000 s | 0.000 s | 123 |
| grid/cond.jsonl | 0.000 s | 0.000 s | 0.050 s | 401 |
| voices/dump.jsonl | 0.000 s | 0.000 s | 0.000 s | 123 |
| voices/voice.jsonl | 0.000 s | 0.000 s | 0.908 s | 571 |
| paced/dump.jsonl | 0.000 s | 0.000 s | 0.000 s | 123 |
| paced/matched.jsonl | 0.000 s | 0.000 s | 0.000 s | 123 |
| paced/paced.jsonl | 0.000 s | 0.000 s | 0.000 s | 121 |

## Decoder cost, host-only

**Host-only:** these times were taken on the Windows desktop harness, not on the Quest. The on-device cost waits for r17-runtime's public opt-in (trail, 2026-12-04T07:16Z). Each partial-result call ran twice on the same decoder state, once with partial words off and once with them on, alternating which went first. The stream table under each run copies the p50, p90 and max of each, with the calls n. Off and on are the same calls, so the two columns compare directly. Across all four runs, the on call's p50 is lower than the off call's in every group, and its p90 is higher.

## Resolution

One wrong fire moves a rate by 1/b of its denominator b. The gated denominators in these tables are:

| Denominator b | Cells | One clip moves the rate by |
|---|---|---|
| 3 | 3 | 33.3 % |
| 2 | 6 | 50.0 % |
| 1 | 30 | 100.0 % |

The other 111 cells are 0/0 and resolve nothing. No denominator resolves 1 %. The largest, 3 clips (3 phr), cannot tell a true rate under 1 % from one at 33 %. Significance is counted per phrase (R6-evaluation-methodology :198), and no denominator here holds more than 3 phrases. The grid and voice runs widen the evidence across groups, but by rule they are never pooled into one denominator.

## The tables, per run

### Run: clean

Wrong-fire rate, gated, then ungated over the same words-on partials; each with the phrases in its denominator and its resolution (100/b):

| Group | Setting | Gated wrong / with a would-be fire | Gated resolution | Ungated wrong / with a would-be fire | Gated negative would-be fires / clips | Ungated negative would-be fires / clips |
|---|---|---|---|---|---|---|
| clean | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |

Beside each gated rate: the wrong fires the final got right, rescues, and truth gain (gated, then ungated):

| Group | Setting | Gated: final got right | Gated: rescues | Gated: gain p50 / p90 | Ungated: final got right | Ungated: rescues | Ungated: gain p50 / p90 |
|---|---|---|---|---|---|---|---|
| clean | k=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 |
| clean | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | T=100 ms | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 |
| clean | T=200 ms | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 |

The stream and the cost: non-empty partials judged, switch off (run base) and on (run clean); the host-only decoder cost per partial call:

| Group | Partials judged, off | Partials judged, on | Calls (n) | Off p50 / p90 / max | On p50 / p90 / max |
|---|---|---|---|---|---|
| clean | 229 | 42 | 3682 | 10.7 µs / 24.0 µs / 233.2 µs | 1.7 µs / 66.0 µs / 428.6 µs |

### Run: grid

Wrong-fire rate, gated, then ungated over the same words-on partials; each with the phrases in its denominator and its resolution (100/b):

| Group | Setting | Gated wrong / with a would-be fire | Gated resolution | Ungated wrong / with a would-be fire | Gated negative would-be fires / clips | Ungated negative would-be fires / clips |
|---|---|---|---|---|---|---|
| clean | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| condition s0.9-snr20 | k=1 | 0/3 (0.0 %), 3 phr | 33.3 % | 0/3 (0.0 %), 3 phr | 0/32 | 0/32 |
| condition s0.9-snr20 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr20 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr20 | T=100 ms | 0/3 (0.0 %), 3 phr | 33.3 % | 0/3 (0.0 %), 3 phr | 0/32 | 0/32 |
| condition s0.9-snr20 | T=200 ms | 0/3 (0.0 %), 3 phr | 33.3 % | 0/3 (0.0 %), 3 phr | 0/32 | 0/32 |
| condition s0.9-snr15 | k=1 | 0/2 (0.0 %), 2 phr | 50.0 % | 0/2 (0.0 %), 2 phr | 0/32 | 0/32 |
| condition s0.9-snr15 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr15 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr15 | T=100 ms | 0/2 (0.0 %), 2 phr | 50.0 % | 0/2 (0.0 %), 2 phr | 0/32 | 0/32 |
| condition s0.9-snr15 | T=200 ms | 0/2 (0.0 %), 2 phr | 50.0 % | 0/2 (0.0 %), 2 phr | 0/32 | 0/32 |
| condition s0.9-snr10 | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/32 | 0/32 |
| condition s0.9-snr10 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr10 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr10 | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/32 | 0/32 |
| condition s0.9-snr10 | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/32 | 0/32 |
| condition s0.9-snr5 | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/32 | 0/32 |
| condition s0.9-snr5 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr5 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s0.9-snr5 | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/32 | 0/32 |
| condition s0.9-snr5 | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/32 | 0/32 |
| condition s1.0-snr20 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr20 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr20 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr20 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr20 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr15 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr15 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr15 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr15 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr15 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr10 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr10 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr10 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr10 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr10 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr5 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr5 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr5 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr5 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.0-snr5 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr20 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr20 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr20 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr20 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr20 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr15 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr15 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr15 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr15 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr15 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr10 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr10 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr10 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr10 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr10 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr5 | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr5 | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr5 | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr5 | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition s1.1-snr5 | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/32 | 0/32 |
| condition clean | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| condition clean | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| condition clean | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| condition clean | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| condition clean | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |

Beside each gated rate: the wrong fires the final got right, rescues, and truth gain (gated, then ungated):

| Group | Setting | Gated: final got right | Gated: rescues | Gated: gain p50 / p90 | Ungated: final got right | Ungated: rescues | Ungated: gain p50 / p90 |
|---|---|---|---|---|---|---|---|
| clean | k=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 |
| clean | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | T=100 ms | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 |
| clean | T=200 ms | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 |
| condition s0.9-snr20 | k=1 | 0/0 | 0/3 | +0.267 s / +0.267 s, n=3 | 0/0 | 0/3 | +0.267 s / +0.267 s, n=3 |
| condition s0.9-snr20 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr20 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr20 | T=100 ms | 0/0 | 0/3 | +0.167 s / +0.167 s, n=3 | 0/0 | 0/3 | +0.167 s / +0.167 s, n=3 |
| condition s0.9-snr20 | T=200 ms | 0/0 | 0/3 | +0.067 s / +0.067 s, n=3 | 0/0 | 0/3 | +0.067 s / +0.067 s, n=3 |
| condition s0.9-snr15 | k=1 | 0/0 | 0/2 | +0.267 s / +2.523 s, n=2 | 0/0 | 0/2 | +0.267 s / +2.523 s, n=2 |
| condition s0.9-snr15 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr15 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr15 | T=100 ms | 0/0 | 0/2 | +0.167 s / +2.423 s, n=2 | 0/0 | 0/2 | +0.167 s / +2.423 s, n=2 |
| condition s0.9-snr15 | T=200 ms | 0/0 | 0/2 | +0.067 s / +2.323 s, n=2 | 0/0 | 0/2 | +0.067 s / +2.323 s, n=2 |
| condition s0.9-snr10 | k=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 |
| condition s0.9-snr10 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr10 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr10 | T=100 ms | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 |
| condition s0.9-snr10 | T=200 ms | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 |
| condition s0.9-snr5 | k=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 |
| condition s0.9-snr5 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr5 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s0.9-snr5 | T=100 ms | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 |
| condition s0.9-snr5 | T=200 ms | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 |
| condition s1.0-snr20 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr20 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr20 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr20 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr20 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr15 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr15 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr15 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr15 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr15 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr10 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr10 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr10 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr10 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr10 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr5 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr5 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr5 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr5 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.0-snr5 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr20 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr20 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr20 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr20 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr20 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr15 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr15 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr15 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr15 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr15 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr10 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr10 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr10 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr10 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr10 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr5 | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr5 | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr5 | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr5 | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition s1.1-snr5 | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition clean | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition clean | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition clean | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition clean | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| condition clean | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |

The stream and the cost: non-empty partials judged, switch off (run grid-off) and on (run grid); the host-only decoder cost per partial call:

| Group | Partials judged, off | Partials judged, on | Calls (n) | Off p50 / p90 / max | On p50 / p90 / max |
|---|---|---|---|---|---|
| clean | 229 | 42 | 3682 | 10.2 µs / 22.8 µs / 133.1 µs | 1.6 µs / 64.5 µs / 473.4 µs |
| condition s0.9-snr20 | 114 | 26 | 3066 | 11.3 µs / 23.6 µs / 896.3 µs | 2.9 µs / 88.5 µs / 1280.3 µs |
| condition s0.9-snr15 | 119 | 23 | 3063 | 11.3 µs / 22.9 µs / 366.9 µs | 2.6 µs / 87.1 µs / 521.8 µs |
| condition s0.9-snr10 | 114 | 22 | 3076 | 11.0 µs / 21.9 µs / 152.9 µs | 2.5 µs / 74.6 µs / 406.3 µs |
| condition s0.9-snr5 | 95 | 15 | 3061 | 10.9 µs / 21.5 µs / 946.0 µs | 2.4 µs / 81.2 µs / 4308.0 µs |
| condition s1.0-snr20 | 112 | 19 | 2902 | 11.8 µs / 24.6 µs / 154.9 µs | 2.9 µs / 120.3 µs / 607.7 µs |
| condition s1.0-snr15 | 112 | 19 | 2900 | 11.2 µs / 22.7 µs / 139.7 µs | 2.6 µs / 88.3 µs / 2044.6 µs |
| condition s1.0-snr10 | 114 | 17 | 2894 | 10.9 µs / 22.6 µs / 180.2 µs | 2.3 µs / 80.2 µs / 1204.4 µs |
| condition s1.0-snr5 | 103 | 11 | 2900 | 10.7 µs / 21.0 µs / 964.6 µs | 2.3 µs / 85.8 µs / 2845.3 µs |
| condition s1.1-snr20 | 106 | 17 | 2775 | 11.3 µs / 22.9 µs / 202.9 µs | 2.5 µs / 98.9 µs / 573.4 µs |
| condition s1.1-snr15 | 106 | 17 | 2755 | 11.1 µs / 22.6 µs / 174.2 µs | 2.5 µs / 100.1 µs / 1450.8 µs |
| condition s1.1-snr10 | 102 | 18 | 2752 | 10.7 µs / 21.9 µs / 268.8 µs | 2.3 µs / 81.5 µs / 1655.3 µs |
| condition s1.1-snr5 | 89 | 9 | 2749 | 10.4 µs / 19.7 µs / 176.7 µs | 2.1 µs / 76.6 µs / 1598.0 µs |
| condition clean | 47 | 12 | 944 | 12.3 µs / 21.1 µs / 91.6 µs | 3.1 µs / 172.9 µs / 607.7 µs |

### Run: voices

Wrong-fire rate, gated, then ungated over the same words-on partials; each with the phrases in its denominator and its resolution (100/b):

| Group | Setting | Gated wrong / with a would-be fire | Gated resolution | Ungated wrong / with a would-be fire | Gated negative would-be fires / clips | Ungated negative would-be fires / clips |
|---|---|---|---|---|---|---|
| clean | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| voice af_heart | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_heart | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_heart | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_heart | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_heart | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_bella | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice af_bella | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_bella | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_bella | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice af_bella | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice af_nicole | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_nicole | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_nicole | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_nicole | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_nicole | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_sarah | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_sarah | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_sarah | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_sarah | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice af_sarah | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bf_emma | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice bf_emma | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bf_emma | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bf_emma | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice bf_emma | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice bf_isabella | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice bf_isabella | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bf_isabella | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bf_isabella | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice bf_isabella | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/16 | 0/16 |
| voice am_michael | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_michael | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_michael | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_michael | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_michael | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_fenrir | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_fenrir | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_fenrir | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_fenrir | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_fenrir | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_puck | k=1 | 0/2 (0.0 %), 2 phr | 50.0 % | 0/2 (0.0 %), 2 phr | 0/16 | 0/16 |
| voice am_puck | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_puck | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice am_puck | T=100 ms | 0/2 (0.0 %), 2 phr | 50.0 % | 0/2 (0.0 %), 2 phr | 0/16 | 0/16 |
| voice am_puck | T=200 ms | 0/2 (0.0 %), 2 phr | 50.0 % | 0/2 (0.0 %), 2 phr | 0/16 | 0/16 |
| voice bm_george | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_george | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_george | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_george | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_george | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_fable | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_fable | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_fable | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_fable | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_fable | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_lewis | k=1 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_lewis | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_lewis | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_lewis | T=100 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |
| voice bm_lewis | T=200 ms | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/16 | 0/16 |

Beside each gated rate: the wrong fires the final got right, rescues, and truth gain (gated, then ungated):

| Group | Setting | Gated: final got right | Gated: rescues | Gated: gain p50 / p90 | Ungated: final got right | Ungated: rescues | Ungated: gain p50 / p90 |
|---|---|---|---|---|---|---|---|
| clean | k=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 |
| clean | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | T=100 ms | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 |
| clean | T=200 ms | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 |
| voice af_heart | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_heart | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_heart | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_heart | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_heart | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_bella | k=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 |
| voice af_bella | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_bella | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_bella | T=100 ms | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 |
| voice af_bella | T=200 ms | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 |
| voice af_nicole | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_nicole | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_nicole | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_nicole | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_nicole | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_sarah | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_sarah | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_sarah | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_sarah | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice af_sarah | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bf_emma | k=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 | 0/0 | 0/1 | +0.267 s / +0.267 s, n=1 |
| voice bf_emma | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bf_emma | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bf_emma | T=100 ms | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 | 0/0 | 0/1 | +0.167 s / +0.167 s, n=1 |
| voice bf_emma | T=200 ms | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 | 0/0 | 0/1 | +0.067 s / +0.067 s, n=1 |
| voice bf_isabella | k=1 | 0/0 | 0/1 | +2.267 s / +2.267 s, n=1 | 0/0 | 0/1 | +2.267 s / +2.267 s, n=1 |
| voice bf_isabella | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bf_isabella | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bf_isabella | T=100 ms | 0/0 | 0/1 | +2.167 s / +2.167 s, n=1 | 0/0 | 0/1 | +2.167 s / +2.167 s, n=1 |
| voice bf_isabella | T=200 ms | 0/0 | 0/1 | +2.067 s / +2.067 s, n=1 | 0/0 | 0/1 | +2.067 s / +2.067 s, n=1 |
| voice am_michael | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_michael | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_michael | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_michael | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_michael | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_fenrir | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_fenrir | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_fenrir | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_fenrir | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_fenrir | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_puck | k=1 | 0/0 | 0/2 | +0.267 s / +0.267 s, n=2 | 0/0 | 0/2 | +0.267 s / +0.267 s, n=2 |
| voice am_puck | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_puck | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice am_puck | T=100 ms | 0/0 | 0/2 | +0.167 s / +0.167 s, n=2 | 0/0 | 0/2 | +0.167 s / +0.167 s, n=2 |
| voice am_puck | T=200 ms | 0/0 | 0/2 | +0.067 s / +0.067 s, n=2 | 0/0 | 0/2 | +0.067 s / +0.067 s, n=2 |
| voice bm_george | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_george | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_george | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_george | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_george | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_fable | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_fable | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_fable | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_fable | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_fable | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_lewis | k=1 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_lewis | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_lewis | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_lewis | T=100 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| voice bm_lewis | T=200 ms | 0/0 | 0/0 | none | 0/0 | 0/0 | none |

The stream and the cost: non-empty partials judged, switch off (run voices-off) and on (run voices); the host-only decoder cost per partial call:

| Group | Partials judged, off | Partials judged, on | Calls (n) | Off p50 / p90 / max | On p50 / p90 / max |
|---|---|---|---|---|---|
| clean | 229 | 42 | 3682 | 11.6 µs / 25.4 µs / 191.7 µs | 1.8 µs / 69.4 µs / 2470.5 µs |
| voice af_heart | 115 | 32 | 2278 | 11.7 µs / 24.2 µs / 90.2 µs | 2.5 µs / 92.0 µs / 369.2 µs |
| voice af_bella | 108 | 36 | 2332 | 11.0 µs / 23.5 µs / 134.1 µs | 2.7 µs / 87.8 µs / 409.9 µs |
| voice af_nicole | 113 | 32 | 2300 | 10.8 µs / 21.8 µs / 77.9 µs | 2.4 µs / 92.0 µs / 677.3 µs |
| voice af_sarah | 107 | 33 | 2501 | 12.5 µs / 28.0 µs / 331.2 µs | 3.2 µs / 117.6 µs / 759.0 µs |
| voice bf_emma | 100 | 27 | 2165 | 12.9 µs / 30.5 µs / 262.5 µs | 2.9 µs / 129.0 µs / 668.1 µs |
| voice bf_isabella | 114 | 28 | 2215 | 12.5 µs / 27.0 µs / 1565.8 µs | 2.5 µs / 131.2 µs / 1269.4 µs |
| voice am_michael | 100 | 25 | 2167 | 12.8 µs / 30.3 µs / 455.1 µs | 2.7 µs / 126.1 µs / 826.3 µs |
| voice am_fenrir | 111 | 29 | 2185 | 12.1 µs / 26.9 µs / 835.9 µs | 2.6 µs / 127.7 µs / 453.0 µs |
| voice am_puck | 98 | 24 | 2130 | 12.4 µs / 26.5 µs / 331.0 µs | 2.7 µs / 142.5 µs / 559.1 µs |
| voice bm_george | 121 | 35 | 2257 | 13.2 µs / 29.9 µs / 178.2 µs | 2.9 µs / 119.7 µs / 1667.4 µs |
| voice bm_fable | 101 | 29 | 2177 | 12.1 µs / 27.2 µs / 115.3 µs | 2.5 µs / 120.9 µs / 980.8 µs |
| voice bm_lewis | 121 | 25 | 2249 | 12.5 µs / 28.5 µs / 228.5 µs | 2.8 µs / 107.3 µs / 507.0 µs |

### Run: paced

Wrong-fire rate, gated, then ungated over the same words-on partials; each with the phrases in its denominator and its resolution (100/b):

| Group | Setting | Gated wrong / with a would-be fire | Gated resolution | Ungated wrong / with a would-be fire | Gated negative would-be fires / clips | Ungated negative would-be fires / clips |
|---|---|---|---|---|---|---|
| clean | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| clean | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| clean | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| paced 20 ms | k=1 | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| paced 20 ms | k=2 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| paced 20 ms | k=3 | 0/0 (no would-be fire), 0 phr | - | 0/0 (no would-be fire), 0 phr | 0/1 | 0/1 |
| paced 20 ms | T=100 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |
| paced 20 ms | T=200 ms | 0/1 (0.0 %), 1 phr | 100.0 % | 0/1 (0.0 %), 1 phr | 0/1 | 0/1 |

Beside each gated rate: the wrong fires the final got right, rescues, and truth gain (gated, then ungated):

| Group | Setting | Gated: final got right | Gated: rescues | Gated: gain p50 / p90 | Ungated: final got right | Ungated: rescues | Ungated: gain p50 / p90 |
|---|---|---|---|---|---|---|---|
| clean | k=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 | 0/0 | 0/1 | +0.261 s / +0.261 s, n=1 |
| clean | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| clean | T=100 ms | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 | 0/0 | 0/1 | +0.161 s / +0.161 s, n=1 |
| clean | T=200 ms | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 | 0/0 | 0/1 | +0.061 s / +0.061 s, n=1 |
| paced 20 ms | k=1 | 0/0 | 0/1 | +0.242 s / +0.242 s, n=1 | 0/0 | 0/1 | +0.242 s / +0.242 s, n=1 |
| paced 20 ms | k=2 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| paced 20 ms | k=3 | 0/0 | 0/0 | none | 0/0 | 0/0 | none |
| paced 20 ms | T=100 ms | 0/0 | 0/1 | +0.142 s / +0.142 s, n=1 | 0/0 | 0/1 | +0.142 s / +0.142 s, n=1 |
| paced 20 ms | T=200 ms | 0/0 | 0/1 | +0.042 s / +0.042 s, n=1 | 0/0 | 0/1 | +0.042 s / +0.042 s, n=1 |

The stream and the cost: non-empty partials judged, switch off (run paced-off) and on (run paced); the host-only decoder cost per partial call:

| Group | Partials judged, off | Partials judged, on | Calls (n) | Off p50 / p90 / max | On p50 / p90 / max |
|---|---|---|---|---|---|
| clean | 229 | 42 | 3682 | 11.7 µs / 27.4 µs / 183.3 µs | 2.0 µs / 72.0 µs / 784.3 µs |
| paced 20 ms | 229 | 42 | 13050 | 19.2 µs / 47.1 µs / 2443.1 µs | 4.0 µs / 89.0 µs / 3536.4 µs |
