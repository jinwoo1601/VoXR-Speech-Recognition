---
type: findings
work: r17-partial-probe
requirements: Planning~/features/r17-partial-probe/requirements.md
---

# r17-partial-probe findings

**TTS-only, provisional.** Every figure here comes from synthetic speech (adr-0008). A TTS number can stop a change, never prove it. No human (R5) audio exists yet.

**Confidence gate bypassed.** The bridge's partials carry text only (`vosk_bridge.cpp` :143-145). So `TryEagerCommit` got a null word-confidence array, and eager condition 7, the minConfidence gate, never ran. A gated rate needs word-level partials (`set_partial_words`). That is a bridge change and out of scope.

This page rules nothing. It neither declares R17 dead nor alive, and it claims no gain as proven. Choosing a stability setting and R17's kill verdict are the maintainer's, at R17's own G0. The kill line it is read against is 03-critique :238: "if that contradiction rate exceeds ~1 % at the chosen stability setting, the proposal is dead".

## The runs

Each figure below is copied from the `partial-probe.md` of the run named over its table, by a script that reads its Rates tables; nothing was retyped. All four runs were staged from `worktree at fcb1c1a` and run from the tree's root in Git Bash, where `BENCH` is `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`.

| Run | Command | Report |
|---|---|---|
| clean | `BENCH --buffer eager --window 2 --partial-probe --out .scratch/r17/clean` | `.scratch/r17/clean/partial-probe.md` |
| grid | `BENCH --buffer eager --window 2 --condition grid --seed 7 --partial-probe --out .scratch/r17/grid` | `.scratch/r17/grid/partial-probe.md` |
| voices | `BENCH --buffer eager --window 2 --voices all --partial-probe --out .scratch/r17/voices` | `.scratch/r17/voices/partial-probe.md` |
| paced | `BENCH --buffer eager --window 2 --paced --partial-probe --out .scratch/r17/paced` | `.scratch/r17/paced/partial-probe.md` |

How to read a rate cell. `a/b (x %)` is contradicted ÷ positive clips with a would-be fire. `p phr` is the number of distinct phrases in that denominator. `0/0 (no would-be fire)` means no clip passed the setting, so the rate is undefined. The gain is the final path's command event minus the would-be fire, in audio time, over the agreeing clips. Rates and gains sit side by side and are never combined.

Each group stands alone. No figure here pools conditions, voices, or the paced pass with anything else.

## Against ~1 %, per setting

The rate is measured on the group named. "At/below" means the measured fraction is 0/n. With these denominators, 0/n cannot resolve 1 %. See *Resolution*.

| Setting | Above ~1 % | At/below ~1 % (0/n) | No would-be fire (undefined) |
|---|---|---|---|
| k=1 | condition s0.9-snr5 1/10 (10.0 %); condition s1.0-snr5 2/9 (22.2 %); voice am_fenrir 1/13 (7.7 %) | clean 0/36; paced 20 ms 0/36; the other 10 conditions; the other 11 voices | condition clean (no positive clips) |
| k=2 | none | conditions s0.9-snr20, s0.9-snr15, s0.9-snr10, s1.1-snr20, s1.1-snr15, s1.1-snr10, s1.1-snr5, voices af_nicole, bm_lewis: each 0/1 | every other group, clean and paced 20 ms included |
| k=3 | none | none | every group |
| T=100 ms | condition s0.9-snr5 1/10 (10.0 %); condition s1.0-snr5 2/9 (22.2 %); voice am_fenrir 1/13 (7.7 %) | clean 0/36; paced 20 ms 0/36; the other 10 conditions; the other 11 voices | condition clean |
| T=200 ms | condition s0.9-snr5 1/10 (10.0 %); voice am_fenrir 1/13 (7.7 %) | clean 0/36; paced 20 ms 0/36; condition s1.0-snr5 0/7; the other 10 conditions; the other 11 voices | condition clean |

Negative clips. No negative clip drew a would-be fire at any setting in any run: clean 0/1, each condition 0/32, condition clean 0/16, each voice 0/16. §2 In 4 counts every negative would-be fire as a contradiction. The probe prints those apart from the positive rate, and since every such count is 0, the rate with them pooled in is the same fraction.

## Resolution

One contradiction moves a rate by 1/n of its denominator. The clean baseline voice gives 0/36 over 15 phrases. A single contradicted clip among those 36 would already read above ~1 %, so this run cannot tell a true rate under ~1 % from one a little above it. At k=1, T=100 ms and T=200 ms each condition and voice with positive clips carries 7 to 14 clips with a would-be fire, one phrase per clip, so a single contradiction there reads well above ~1 % (for example 1/13 = 7.7 % for am_fenrir). Significance is counted per phrase (R6-evaluation-methodology :198), and no denominator here holds more than 15 phrases. The grid and voice runs widen the evidence across groups, but by rule they are never pooled into one denominator.

## Clean, the baseline voice

Run: clean.

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires |
|---|---|---|---|---|---|---|
| clean | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |

Gain, p50 / p90 with n (agreeing clips):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| clean | +0.693 s / +0.944 s, n=36 | none | none | +0.593 s / +0.844 s, n=36 | +0.493 s / +0.744 s, n=36 |

## The grid, seed 7, per condition

Run: grid. Its `clean` group repeats the clean run exactly (0/36, 15 phrases, the same gains), so it is left out here. `condition clean` is the negative set's 16 clean renders: 0 positive clips, so only its negative column means anything.

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires |
|---|---|---|---|---|---|---|
| condition s0.9-snr20 | 0/14 (0.0 %), 14 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/14 (0.0 %), 14 phr | 0/14 (0.0 %), 14 phr | 0/32 |
| condition s0.9-snr15 | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/32 |
| condition s0.9-snr10 | 0/11 (0.0 %), 11 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/11 (0.0 %), 11 phr | 0/11 (0.0 %), 11 phr | 0/32 |
| condition s0.9-snr5 | 1/10 (10.0 %), 10 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 1/10 (10.0 %), 10 phr | 1/10 (10.0 %), 10 phr | 0/32 |
| condition s1.0-snr20 | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/32 |
| condition s1.0-snr15 | 0/12 (0.0 %), 12 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/32 |
| condition s1.0-snr10 | 0/11 (0.0 %), 11 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/11 (0.0 %), 11 phr | 0/11 (0.0 %), 11 phr | 0/32 |
| condition s1.0-snr5 | 2/9 (22.2 %), 9 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 2/9 (22.2 %), 9 phr | 0/7 (0.0 %), 7 phr | 0/32 |
| condition s1.1-snr20 | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/32 |
| condition s1.1-snr15 | 0/12 (0.0 %), 12 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/32 |
| condition s1.1-snr10 | 0/11 (0.0 %), 11 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/11 (0.0 %), 11 phr | 0/11 (0.0 %), 11 phr | 0/32 |
| condition s1.1-snr5 | 0/8 (0.0 %), 8 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/8 (0.0 %), 8 phr | 0/8 (0.0 %), 8 phr | 0/32 |
| condition clean | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/16 |

Gain, p50 / p90 with n (agreeing clips):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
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

## The 12 Kokoro voices, per voice

Run: voices. All 12 named voices were present. Its `clean` group repeats the clean run exactly, so it is left out here.

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires |
|---|---|---|---|---|---|---|
| voice af_heart | 0/12 (0.0 %), 12 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/16 |
| voice af_bella | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice af_nicole | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice af_sarah | 0/12 (0.0 %), 12 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/12 (0.0 %), 12 phr | 0/12 (0.0 %), 12 phr | 0/16 |
| voice bf_emma | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bf_isabella | 0/14 (0.0 %), 14 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/14 (0.0 %), 14 phr | 0/14 (0.0 %), 14 phr | 0/16 |
| voice am_michael | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice am_fenrir | 1/13 (7.7 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 1/13 (7.7 %), 13 phr | 1/13 (7.7 %), 13 phr | 0/16 |
| voice am_puck | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bm_george | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bm_fable | 0/13 (0.0 %), 13 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |
| voice bm_lewis | 0/13 (0.0 %), 13 phr | 0/1 (0.0 %), 1 phr | 0/0 (no would-be fire), 0 phr | 0/13 (0.0 %), 13 phr | 0/13 (0.0 %), 13 phr | 0/16 |

Gain, p50 / p90 with n (agreeing clips):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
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

## Paced, the device-like 20 ms cadence

Run: paced.

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms | Negative would-be fires |
|---|---|---|---|---|---|---|
| paced 20 ms | 0/36 (0.0 %), 15 phr | 0/0 (no would-be fire), 0 phr | 0/0 (no would-be fire), 0 phr | 0/36 (0.0 %), 15 phr | 0/36 (0.0 %), 15 phr | 0/1 |

Gain, p50 / p90 with n (agreeing clips):

| Group | k=1 | k=2 | k=3 | T=100 ms | T=200 ms |
|---|---|---|---|---|---|
| paced 20 ms | +0.724 s / +0.962 s, n=36 | none | none | +0.624 s / +0.862 s, n=36 | +0.524 s / +0.762 s, n=36 |

The 20 ms cadence did not yield more partials on this corpus. The report's own line reads `Non-empty partials judged, side by side: clean 229; paced 20 ms 229.` Each partial arrives earlier instead. In `cease_fire.wav` the Commit partial "cease fire" is at 0.939 s fast and 0.880 s paced. That moves the would-be fires earlier, which widens the gains (k=1 p50 +0.724 s paced against +0.693 s fast). Inferred cause: the bridge emits a partial only when its text changes (`vosk_bridge.cpp` :143-145), so a finer push moves each change earlier rather than adding one. The paced group's gain is measured in audio time on the probe's own world. The paced scoring world runs on the wall clock, so no fire-equality guard covers this group.

## What the contradictions are

Four distinct clips account for every contradiction. Each has the same shape in the log. A partial commits, a later partial revises the text, and the final path fires nothing. In three clips the committing partial ends "… all". In disable_all__s0.9-snr5 the contradicted fire is the earlier misheard "disengage". The run's `report.md` classes each of the four clips `missed`. The probe counts them as contradictions under §2 In 4's definition, whatever the partial committed.

| Group | Clip | Log rows (audio time, judged text, verdict) | Settings contradicted |
|---|---|---|---|
| voice am_fenrir | enable_all__am_fenrir.wav | 0.939 "enable" None; 1.365 "enable all" Commit mode_all(); 1.621 "enable" None | k=1, T=100 ms, T=200 ms |
| condition s0.9-snr5 | disable_all__s0.9-snr5.wav | 0.939 "disengage" Commit cease_fire(); 1.195 "disable all" Commit mode_disable(); 1.365 "disable" None | k=1, T=100 ms, T=200 ms (each on cease_fire()) |
| condition s1.0-snr5 | enable_all__s1.0-snr5.wav | 0.683 "enable" None; 1.195 "enable all" Commit mode_all(); 1.365 "enable" None | k=1, T=100 ms |
| condition s1.0-snr5 | disable_all__s1.0-snr5.wav | 0.939 "disable" None; 1.195 "disable all" Commit mode_disable(); 1.365 "disable" None | k=1, T=100 ms |

In the two s1.0-snr5 clips the revising partial at 1.365 s lands more than 100 ms and less than 200 ms after the Commit at 1.195 s. So it breaks T=200 ms and not T=100 ms, so this is the one place the settings separate. In disable_all__s0.9-snr5 the first Commit is a misheard "disengage" at 0.939 s, and the next partial comes at 1.195 s, more than 200 ms later, so even T=200 ms passes it.

## Why k=2 and k=3 almost never fire

Measured: in the clean run 36 partials drew a Commit, one per agreeing clip, and k=2 fired on no clip. Inferred: a partial is emitted only when its text changes, and a Commit needs the judged text to span exactly one complete, unextendable command. The next changed partial adds or drops a word, so it rarely still commits the same command. On this corpus, k≥2 is close to "never fire on a partial" rather than a stricter version of k=1.
