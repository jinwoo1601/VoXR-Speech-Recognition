---
type: findings
work: r17-rescore
requirements: Planning~/features/r17-rescore/requirements.md
---

# r17-rescore findings

**TTS-only, provisional.** Every figure here comes from synthetic speech (adr-0008). A TTS number can stop a change, never prove it. No human (R5) audio exists yet.

**Confidence gate bypassed; this re-score is ungated.** The bridge's partials carry text only (`vosk_bridge.cpp` :143-145), so `TryEagerCommit` got a null word-confidence array and eager condition 7, the confidence gate, never ran. This re-score therefore does not decide R17's kill. Per adr-0009 only the gated rerun of r17-partial-words counts toward the kill.

This page rules nothing. It neither declares R17 dead nor alive, picks no stability setting T, and claims no gain proven. The kill verdict and the choice of T are the human's, at the verdict after r17-partial-words.

## The runs

Each figure below comes from the `partial-probe.md` of the run named over its table. The per-run tables were printed by `python3 "Planning~/features/r17-rescore/truth_tables.py" .scratch/r17-rescore`, which copies the cells of each report's `## Truth — <group>` tables and computes nothing. The clip lists are copied from each report's `## Wrong fires` and `## Rescues` sections. All four runs were staged from `worktree at c618d53` and run from the tree's root in Git Bash, where `BENCH` is `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`.

| Run | Command | Report |
|---|---|---|
| clean | `BENCH --buffer eager --window 2 --partial-probe --out .scratch/r17-rescore/clean` | `.scratch/r17-rescore/clean/partial-probe.md` |
| grid | `BENCH --buffer eager --window 2 --condition grid --seed 7 --partial-probe --out .scratch/r17-rescore/grid` | `.scratch/r17-rescore/grid/partial-probe.md` |
| voices | `BENCH --buffer eager --window 2 --voices all --partial-probe --out .scratch/r17-rescore/voices` | `.scratch/r17-rescore/voices/partial-probe.md` |
| paced | `BENCH --buffer eager --window 2 --paced --partial-probe --out .scratch/r17-rescore/paced` | `.scratch/r17-rescore/paced/partial-probe.md` |

All 12 Kokoro voices were present; no report says `voices: baseline only — Kokoro not provisioned`.

**The logs are the probe's.** `python3 "Planning~/features/r17-rescore/reproduce.py" .scratch/r17-rescore` printed `135 cells compared, 0 mismatches`. Every contradiction-against-the-final fraction and phrase count in the r17-partial-probe findings tables equals the re-made run's, so the re-made logs reproduce the probe's.

How to read a cell. Truth is the clip's manifest case, its expected intent and slots. A would-be fire is right when the bench's own rule, `JoinedScorer.Classify`, would class it `correct-fire`; otherwise it is wrong. A wrong-fire rate `a/b (x %), p phr` is wrong ÷ positive clips with a would-be fire, with `p` distinct phrases in that denominator; `0/0 (no would-be fire)` means no clip passed the setting, so the rate is undefined. Negative clips' would-be fires, each wrong, are counted apart. A rescue is a right would-be fire on a clip where the final path fired nothing or a command that is not the truth, shown out of the right would-be fires. The truth gain is the final path's command event minus the would-be fire, in audio time, over clips where the would-be fire is right and the final fired the same command. Rates, rescues and gains sit side by side, never combined or netted, and every group stands alone: no figure pools conditions, voices or the paced pass. Each run's own `clean` group is printed as the report gives it.

## Per setting, across the groups

Each group is read on its own; this lists where the groups stand, it does not pool them.

- **Wrong fires.** One group has any: condition s0.9-snr5, 1/10 (10.0 %, 10 phr) at k=1, T=100 ms and T=200 ms. Every other group with a would-be fire reads 0/b at every setting. k=2 fires on at most 1 clip in a group and k=3 on none.
- **Negative clips.** No negative clip drew a would-be fire at any setting in any run: clean and paced 0/1, each condition 0/32, condition clean 0/16, each voice 0/16.
- **Wrong fires the final got right.** 0 of 1 in condition s0.9-snr5; no other group has a wrong fire.
- **Rescues.** Condition s1.0-snr5, 2/9 at k=1 and T=100 ms, 0/7 at T=200 ms; voice am_fenrir, 1/13 at k=1, T=100 ms and T=200 ms. Every other group: 0 rescues.
- **Gains.** At k=1 the truth gain's p50 runs from +0.512 s (condition s1.1-snr10, n=11) to +0.944 s (voice af_heart n=12, af_bella n=13, am_fenrir n=12). No gain is claimed proven.

## What the probe's four contradictions are, against the truth

The probe's four contradicted clips all had the final path fire nothing. Against the truth, three are rescues and one is a wrong fire.

Wrong fires (grid run, `## Wrong fires`):

- condition s0.9-snr5, k=1, disable_all__s0.9-snr5.wav: would-be cease_fire() at 0.939 s; final none; truth mode_disable()
- condition s0.9-snr5, T=100 ms, disable_all__s0.9-snr5.wav: would-be cease_fire() at 1.039 s; final none; truth mode_disable()
- condition s0.9-snr5, T=200 ms, disable_all__s0.9-snr5.wav: would-be cease_fire() at 1.139 s; final none; truth mode_disable()

Rescues (grid run and voices run, `## Rescues`):

- condition s1.0-snr5, k=1, enable_all__s1.0-snr5.wav: would-be mode_all() at 1.195 s; final none; truth mode_all()
- condition s1.0-snr5, k=1, disable_all__s1.0-snr5.wav: would-be mode_disable() at 1.195 s; final none; truth mode_disable()
- condition s1.0-snr5, T=100 ms, enable_all__s1.0-snr5.wav: would-be mode_all() at 1.295 s; final none; truth mode_all()
- condition s1.0-snr5, T=100 ms, disable_all__s1.0-snr5.wav: would-be mode_disable() at 1.295 s; final none; truth mode_disable()
- voice am_fenrir, k=1, enable_all__am_fenrir.wav: would-be mode_all() at 1.365 s; final none; truth mode_all()
- voice am_fenrir, T=100 ms, enable_all__am_fenrir.wav: would-be mode_all() at 1.465 s; final none; truth mode_all()
- voice am_fenrir, T=200 ms, enable_all__am_fenrir.wav: would-be mode_all() at 1.565 s; final none; truth mode_all()

The clean and paced runs list none of either.

## Resolution

One wrong fire moves a rate by 1/b of its denominator b. The denominators in these tables and their step, computed from the generated tables:

| Denominator b | One clip moves the rate by |
|---|---|
| 36 | 2.8 % |
| 14 | 7.1 % |
| 13 | 7.7 % |
| 12 | 8.3 % |
| 11 | 9.1 % |
| 10 | 10.0 % |
| 9 | 11.1 % |
| 8 | 12.5 % |
| 7 | 14.3 % |
| 1 | 100.0 % |

So 1 % is not resolvable on any of these denominators: the clean and paced groups' 0/36 (15 phr) cannot tell a true rate under 1 % from one at 2.8 %; each condition or voice group's denominator at k=1 and the T settings, 7 to 14 clips with as many phrases, cannot tell it from 7 % to 14 %; and k=2's 0/1 (1 phr) resolves nothing. Significance is counted per phrase (R6-evaluation-methodology :198), and no denominator here holds more than 15 phrases. The grid and voice runs widen the evidence across groups, but by rule they are never pooled into one denominator.

## The tables, per run

### Run: clean

Wrong-fire rate, wrong ÷ positive clips with a would-be fire, with the phrases in that denominator:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires / clips, every setting |
|---|---|---|---|---|---|---|
| clean | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |

Wrong fires the final got right, out of the wrong would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |

Rescues (right would-be fire, final fired nothing or not the truth), out of the right would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/36 | 0/0 | 0/0 | 0/36 | 0/36 |

Truth gain, p50 / p90 with n (right would-be fire, final fired the same command):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | +0.693 s / +0.944 s, n=36 | none | none | +0.593 s / +0.844 s, n=36 | +0.493 s / +0.744 s, n=36 |

### Run: grid

Wrong-fire rate, wrong ÷ positive clips with a would-be fire, with the phrases in that denominator:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires / clips, every setting |
|---|---|---|---|---|---|---|
| clean | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |
| condition s0.9-snr20 | 0/14 (0.0 %), 14 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/14 (0.0 %), 14 phr | 0/14 (0.0 %), 14 phr | 0/32 |
| condition s0.9-snr15 | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/32 |
| condition s0.9-snr10 | 0/11 (0.0 %), 11 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/11 (0.0 %), 11 phr | 0/11 (0.0 %), 11 phr | 0/32 |
| condition s0.9-snr5 | 1/10 (10.0 %), 10 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 1/10 (10.0 %), 10 phr | 1/10 (10.0 %), 10 phr | 0/32 |
| condition s1.0-snr20 | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/32 |
| condition s1.0-snr15 | 0/12 (0.0 %), 12 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/32 |
| condition s1.0-snr10 | 0/11 (0.0 %), 11 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/11 (0.0 %), 11 phr | 0/11 (0.0 %), 11 phr | 0/32 |
| condition s1.0-snr5 | 0/9 (0.0 %), 9 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/9 (0.0 %), 9 phr | 0/7 (0.0 %), 7 phr | 0/32 |
| condition s1.1-snr20 | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/32 |
| condition s1.1-snr15 | 0/12 (0.0 %), 12 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/32 |
| condition s1.1-snr10 | 0/11 (0.0 %), 11 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/11 (0.0 %), 11 phr | 0/11 (0.0 %), 11 phr | 0/32 |
| condition s1.1-snr5 | 0/8 (0.0 %), 8 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/8 (0.0 %), 8 phr | 0/8 (0.0 %), 8 phr | 0/32 |
| condition clean | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/16 |

Wrong fires the final got right, out of the wrong would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s0.9-snr20 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s0.9-snr15 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s0.9-snr10 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s0.9-snr5 | 0/1 | 0/0 | 0/0 | 0/1 | 0/1 |
| condition s1.0-snr20 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.0-snr15 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.0-snr10 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.0-snr5 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.1-snr20 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.1-snr15 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.1-snr10 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition s1.1-snr5 | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| condition clean | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |

Rescues (right would-be fire, final fired nothing or not the truth), out of the right would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/36 | 0/0 | 0/0 | 0/36 | 0/36 |
| condition s0.9-snr20 | 0/14 | 0/1 | 0/0 | 0/14 | 0/14 |
| condition s0.9-snr15 | 0/13 | 0/1 | 0/0 | 0/13 | 0/13 |
| condition s0.9-snr10 | 0/11 | 0/1 | 0/0 | 0/11 | 0/11 |
| condition s0.9-snr5 | 0/9 | 0/0 | 0/0 | 0/9 | 0/9 |
| condition s1.0-snr20 | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| condition s1.0-snr15 | 0/12 | 0/0 | 0/0 | 0/12 | 0/12 |
| condition s1.0-snr10 | 0/11 | 0/0 | 0/0 | 0/11 | 0/11 |
| condition s1.0-snr5 | 2/9 | 0/0 | 0/0 | 2/9 | 0/7 |
| condition s1.1-snr20 | 0/13 | 0/1 | 0/0 | 0/13 | 0/13 |
| condition s1.1-snr15 | 0/12 | 0/1 | 0/0 | 0/12 | 0/12 |
| condition s1.1-snr10 | 0/11 | 0/1 | 0/0 | 0/11 | 0/11 |
| condition s1.1-snr5 | 0/8 | 0/1 | 0/0 | 0/8 | 0/8 |
| condition clean | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |

Truth gain, p50 / p90 with n (right would-be fire, final fired the same command):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | +0.693 s / +0.944 s, n=36 | none | none | +0.593 s / +0.844 s, n=36 | +0.493 s / +0.744 s, n=36 |
| condition s0.9-snr20 | +0.939 s / +1.035 s, n=14 | +0.523 s / +0.523 s, n=1 | none | +0.839 s / +0.935 s, n=14 | +0.739 s / +0.835 s, n=14 |
| condition s0.9-snr15 | +0.689 s / +1.205 s, n=13 | +0.256 s / +0.256 s, n=1 | none | +0.589 s / +1.105 s, n=13 | +0.489 s / +1.005 s, n=13 |
| condition s0.9-snr10 | +0.689 s / +1.035 s, n=11 | +0.256 s / +0.256 s, n=1 | none | +0.589 s / +0.935 s, n=11 | +0.489 s / +0.835 s, n=11 |
| condition s0.9-snr5 | +0.688 s / +1.205 s, n=9 | none | none | +0.588 s / +1.105 s, n=9 | +0.488 s / +1.005 s, n=9 |
| condition s1.0-snr20 | +0.688 s / +0.944 s, n=13 | none | none | +0.588 s / +0.844 s, n=13 | +0.488 s / +0.744 s, n=13 |
| condition s1.0-snr15 | +0.684 s / +0.939 s, n=12 | none | none | +0.584 s / +0.839 s, n=12 | +0.484 s / +0.739 s, n=12 |
| condition s1.0-snr10 | +0.683 s / +0.773 s, n=11 | none | none | +0.583 s / +0.673 s, n=11 | +0.483 s / +0.573 s, n=11 |
| condition s1.0-snr5 | +0.684 s / +0.939 s, n=7 | none | none | +0.584 s / +0.839 s, n=7 | +0.484 s / +0.739 s, n=7 |
| condition s1.1-snr20 | +0.689 s / +1.195 s, n=13 | +0.512 s / +0.512 s, n=1 | none | +0.589 s / +1.095 s, n=13 | +0.489 s / +0.995 s, n=13 |
| condition s1.1-snr15 | +0.684 s / +0.939 s, n=12 | +0.256 s / +0.256 s, n=1 | none | +0.584 s / +0.839 s, n=12 | +0.484 s / +0.739 s, n=12 |
| condition s1.1-snr10 | +0.512 s / +0.939 s, n=11 | +0.256 s / +0.256 s, n=1 | none | +0.412 s / +0.839 s, n=11 | +0.312 s / +0.739 s, n=11 |
| condition s1.1-snr5 | +0.684 s / +1.195 s, n=8 | +0.256 s / +0.256 s, n=1 | none | +0.584 s / +1.095 s, n=8 | +0.484 s / +0.995 s, n=8 |
| condition clean | none | none | none | none | none |

### Run: voices

Wrong-fire rate, wrong ÷ positive clips with a would-be fire, with the phrases in that denominator:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires / clips, every setting |
|---|---|---|---|---|---|---|
| clean | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |
| voice af_heart | 0/12 (0.0 %), 12 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/16 |
| voice af_bella | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice af_nicole | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice af_sarah | 0/12 (0.0 %), 12 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/16 |
| voice bf_emma | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bf_isabella | 0/14 (0.0 %), 14 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/14 (0.0 %), 14 phr | 0/14 (0.0 %), 14 phr | 0/16 |
| voice am_michael | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice am_fenrir | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice am_puck | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bm_george | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bm_fable | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bm_lewis | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |

Wrong fires the final got right, out of the wrong would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice af_heart | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice af_bella | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice af_nicole | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice af_sarah | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice bf_emma | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice bf_isabella | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice am_michael | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice am_fenrir | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice am_puck | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice bm_george | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice bm_fable | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| voice bm_lewis | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |

Rescues (right would-be fire, final fired nothing or not the truth), out of the right would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/36 | 0/0 | 0/0 | 0/36 | 0/36 |
| voice af_heart | 0/12 | 0/0 | 0/0 | 0/12 | 0/12 |
| voice af_bella | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| voice af_nicole | 0/13 | 0/1 | 0/0 | 0/13 | 0/13 |
| voice af_sarah | 0/12 | 0/0 | 0/0 | 0/12 | 0/12 |
| voice bf_emma | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| voice bf_isabella | 0/14 | 0/0 | 0/0 | 0/14 | 0/14 |
| voice am_michael | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| voice am_fenrir | 1/13 | 0/0 | 0/0 | 1/13 | 1/13 |
| voice am_puck | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| voice bm_george | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| voice bm_fable | 0/13 | 0/0 | 0/0 | 0/13 | 0/13 |
| voice bm_lewis | 0/13 | 0/1 | 0/0 | 0/13 | 0/13 |

Truth gain, p50 / p90 with n (right would-be fire, final fired the same command):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | +0.693 s / +0.944 s, n=36 | none | none | +0.593 s / +0.844 s, n=36 | +0.493 s / +0.744 s, n=36 |
| voice af_heart | +0.944 s / +1.201 s, n=12 | none | none | +0.844 s / +1.101 s, n=12 | +0.744 s / +1.001 s, n=12 |
| voice af_bella | +0.944 s / +1.029 s, n=13 | none | none | +0.844 s / +0.929 s, n=13 | +0.744 s / +0.829 s, n=13 |
| voice af_nicole | +0.773 s / +1.201 s, n=13 | +0.523 s / +0.523 s, n=1 | none | +0.673 s / +1.101 s, n=13 | +0.573 s / +1.001 s, n=13 |
| voice af_sarah | +0.939 s / +1.028 s, n=12 | none | none | +0.839 s / +0.928 s, n=12 | +0.739 s / +0.828 s, n=12 |
| voice bf_emma | +0.689 s / +1.035 s, n=13 | none | none | +0.589 s / +0.935 s, n=13 | +0.489 s / +0.835 s, n=13 |
| voice bf_isabella | +0.773 s / +1.201 s, n=14 | none | none | +0.673 s / +1.101 s, n=14 | +0.573 s / +1.001 s, n=14 |
| voice am_michael | +0.773 s / +1.035 s, n=13 | none | none | +0.673 s / +0.935 s, n=13 | +0.573 s / +0.835 s, n=13 |
| voice am_fenrir | +0.944 s / +1.035 s, n=12 | none | none | +0.844 s / +0.935 s, n=12 | +0.744 s / +0.835 s, n=12 |
| voice am_puck | +0.779 s / +1.205 s, n=13 | none | none | +0.679 s / +1.105 s, n=13 | +0.579 s / +1.005 s, n=13 |
| voice bm_george | +0.772 s / +1.201 s, n=13 | none | none | +0.672 s / +1.101 s, n=13 | +0.572 s / +1.001 s, n=13 |
| voice bm_fable | +0.779 s / +1.035 s, n=13 | none | none | +0.679 s / +0.935 s, n=13 | +0.579 s / +0.835 s, n=13 |
| voice bm_lewis | +0.768 s / +1.034 s, n=13 | +0.267 s / +0.267 s, n=1 | none | +0.668 s / +0.934 s, n=13 | +0.568 s / +0.834 s, n=13 |

### Run: paced

Wrong-fire rate, wrong ÷ positive clips with a would-be fire, with the phrases in that denominator:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires / clips, every setting |
|---|---|---|---|---|---|---|
| clean | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |
| paced 20 ms | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |

Wrong fires the final got right, out of the wrong would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |
| paced 20 ms | 0/0 | 0/0 | 0/0 | 0/0 | 0/0 |

Rescues (right would-be fire, final fired nothing or not the truth), out of the right would-be fires:

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | 0/36 | 0/0 | 0/0 | 0/36 | 0/36 |
| paced 20 ms | 0/36 | 0/0 | 0/0 | 0/36 | 0/36 |

Truth gain, p50 / p90 with n (right would-be fire, final fired the same command):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | +0.693 s / +0.944 s, n=36 | none | none | +0.593 s / +0.844 s, n=36 | +0.493 s / +0.744 s, n=36 |
| paced 20 ms | +0.724 s / +0.962 s, n=36 | none | none | +0.624 s / +0.862 s, n=36 | +0.524 s / +0.762 s, n=36 |

