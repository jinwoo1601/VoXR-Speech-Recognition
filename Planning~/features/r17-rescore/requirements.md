---
type: requirements
work: r17-rescore
status: locked
locked: "2026-12-04, the human: \"Lock\""
sources:
  - "Planning~/design-docs/r17-eager-commit/design.md (locked 2026-12-04, \"Lock it\"), backlog row r17-rescore and The phases, Phase 1"
  - "Planning~/design-docs/r17-eager-commit/decisions/adr-0009-kill-every-group-gated.md (the human's ruling 2026-12-04, \"Every group, gated (Recommended)\")"
  - "memory~/items/r17-eager-commit.md (the human's G0 ruling 2026-12-04, \"Agreed\": the kill is the wrong-fire rate against the truth; rescues reported beside it, never counted against R17)"
  - "Planning~/features/r17-partial-probe/findings.md and requirements.md (the probe whose logs this re-scores)"
  - "Planning~/features/r17-rescore/trail.md (G0 2026-12-04T04:52Z, \"Go\")"
---

# r17-rescore requirements

## 1. Why

This is for the maintainer, who rules on R17 (eager commit on partials) after phase 2. It is also for any future R37 reopening, which must cite the measured rate (ruling 8).

The r17-partial-probe measured a contradiction rate against the final path's fire, not against what the speaker said. Its four contradictions were all clips the final path missed. In three of them the partial committed the right command (a rescue). So that rate counted rescues against R17.

The human's G0 ruling on R17 (2026-12-04, "Agreed") set the kill metric as the wrong-fire rate judged against the truth, with rescues reported beside it and never counted against R17.

This work is the design's phase 1. It re-scores the probe's partial logs against the truth, per group, never pooled: wrong fires, rescues and gains at each probe setting. It is ungated: the logs carry text-only partials, so eager condition 7, the confidence gate, never ran. It is reported, and it never kills. Per adr-0009, only the gated rerun of phase 2, r17-partial-words, counts toward the kill.

What is protected when a trade-off forces a cut: no package behaviour changes, and no figure is quoted without its n.

## 2. Scope

- In:
  1. The truth for each clip is its manifest case's expected intent and expected slots (`JoinedInput.ManifestCase.ExpectedIntent` / `ExpectedSlots`). This is the same truth the bench's `report.md` classes against. A negative clip has no expected intent.
  2. A would-be fire is right when it would score `correct-fire` under the bench's own class rule (`JoinedScorer.Classify`: same intent, every expected slot matched by name and value, no extra slot). Otherwise it is a wrong fire: another intent, a wrong or missing or extra slot, or any would-be fire on a negative clip.
  3. Per group and per probe setting (k=1, k=2, k=3, T=100 ms, T=200 ms; the probe's settings, unchanged), the probe report gives:
     - the wrong-fire rate as wrong ÷ positive clips with a would-be fire, printed as a fraction with both counts and the number of distinct phrases in the denominator;
     - would-be fires on negative clips, every one wrong, counted apart;
     - rescues: the right would-be fires on clips where the final path fired nothing or a command that is not the truth, as a count with n;
     - beside the wrong fires, how many of them the final path got right (fired the truth), as a count;
     - gains: p50 and p90 with n, from the would-be fire to the final path's command event in audio time, over the clips where the would-be fire is right and the final path fired that same command.

     Rates, rescues and gains sit side by side. They are never combined, netted or pooled across groups.
  4. The logs re-scored are the probe's: the same four runs (clean; grid at seed 7 with the negative set; the 12 Kokoro voices; paced at 20 ms), produced by the probe's own commands. The probe's .scratch outputs are not on disk, so the runs are re-made. Fast mode is deterministic per clip, condition, voice, seed and config (audio-bench design), so the re-made logs reproduce the probe's. The probe's existing contradiction-against-the-final figures stay in the report, so the reproduction is checked.
  5. The report header states TTS-only and provisional (adr-0008). It states the confidence gate (condition 7) was bypassed because partials carry text only. It states that the re-score is ungated and does not decide R17's kill (adr-0009).
  6. A findings page, Planning~/features/r17-rescore/findings.md. It gives, per group and per setting, the wrong-fire rates, rescues and gains, each figure copied from a named run's report with the command that made it. It gives the resolution each rate has: 1 % is not resolvable on these denominators, and significance is counted per phrase (R6-evaluation-methodology :198). It neither declares R17 dead nor alive, neither picks T nor claims a gain proven.
  7. Runs without `--partial-probe` are unchanged.
- Out:
  1. Any change under Runtime/, Editor/, NativeBridge~/, Samples~/, Tests~/, or package.json. A needed change there is a scope stop. Owner: r17-partial-words, which carries the bridge change.
  2. Partial words (`set_partial_words`), the confidence-gated rate and the gated rerun with per-partial decoder cost. Owner: r17-partial-words.
  3. The kill verdict and the choice of T. Owner: the human, at the verdict after r17-partial-words (adr-0009).
  4. The runtime path, stability hold, watermark and double-fire tests. Owner: r17-runtime, only on a keep verdict.
  5. New stability settings beyond the probe's five. Owner: none this cycle.
  6. Human (R5) audio. The numbers stay provisional until it exists.
  7. R37 and any retraction. Closed for the cycle (ruling 8).
- Depends on: none (r17-partial-probe is merged).

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `BENCH` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`. `CHECK <verb>` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/r17-rescore/stage recogniser && (cd .scratch/r17-rescore/stage && dotnet build -v q --nologo && dotnet run --no-build -- --bench <verb>)`. Each criterion is proven at G2 on the tree that lands. None is held: the hold-list (on-device Quest criteria, a re-pin of NativeBridge~/harness/expectations.json, a person's listening approval of new TTS voices) covers none of them.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Known toys: the probe's truth scoring classifies hand-made timelines as stated. A would-be fire of the expected intent and slots → right. Another intent → wrong. Same intent, another slot value → wrong. Same intent, an extra slot → wrong. Any would-be fire on a negative clip → wrong, counted apart from the positive rate. A right would-be fire where the final path fires nothing → rescue. A right would-be fire where the final path fires another command → rescue. A wrong would-be fire where the final path fires the truth → wrong, and counted as final-right. A right would-be fire where the final fires the same command → right, and in the gain. | Run: `CHECK partial-check` exits 0 with every row passing, the probe's existing 14 rows included, each case above a named row. | no | §2 In 1-3 |
| A2 | Clean: per setting, the wrong-fire rate with phrase count, negative would-be fires apart, rescues, wrong-fires-the-final-got-right, and p50/p90 gain with n, side by side. | Run: `BENCH --buffer eager --window 2 --partial-probe --out .scratch/r17-rescore/clean` exits 0, and its `partial-probe.md` gives a row per setting (k=1, k=2, k=3, T=100 ms, T=200 ms) in that form. | no | §2 In 3 |
| A3 | Grid and negative set, per condition, never pooled. | Run: `BENCH --buffer eager --window 2 --condition grid --seed 7 --partial-probe --out .scratch/r17-rescore/grid` exits 0; its `partial-probe.md` gives each setting's truth-scored row per each of the 12 conditions with n, and negative would-be fires per condition apart. | no | §2 In 3-4; audio-bench adr-0007 |
| A4 | Voices, per voice, never pooled. | Run: `BENCH --buffer eager --window 2 --voices all --partial-probe --out .scratch/r17-rescore/voices` exits 0, and its `partial-probe.md` gives each setting's truth-scored row per voice with n (where Kokoro is not provisioned it says `voices: baseline only — Kokoro not provisioned` and the findings page says so). | no | §2 In 4 |
| A5 | Paced. | Run: `BENCH --buffer eager --window 2 --paced --partial-probe --out .scratch/r17-rescore/paced` exits 0, and its `partial-probe.md` gives the same per-setting truth-scored rows. | no | §2 In 4 |
| A6 | The logs are the probe's: in each of A2-A5's reports, every group's contradiction-against-the-final fraction and phrase count, at every setting, equals the figure for that group and setting in Planning~/features/r17-partial-probe/findings.md. | Run: `python3 "Planning~/features/r17-rescore/reproduce.py" .scratch/r17-rescore` exits 0 and prints `0 mismatches` with the number of cells compared, which equals every rate cell in the probe's findings tables. | no | §2 In 4 |
| A7 | Honest header: each of A2-A5's `partial-probe.md` states TTS-only, provisional, the confidence gate bypassed, and that the re-score is ungated and does not decide the kill. | Run: `grep -c 'TTS-only'`, `grep -c 'provisional'`, `grep -ci 'confidence gate.*bypassed'` and `grep -ci 'ungated'` on each print at least 1. | no | §2 In 5; adr-0008; adr-0009 |
| A8 | Nothing else moves: a run without `--partial-probe` gives the same report as main's. | Run: `BENCH --buffer eager --window 2 --out .scratch/r17-rescore/base` here and in a `git worktree` of `main`; the two `report.md` files `cmp` equal once the line beginning `Staged from:` is dropped from both. | no | §2 In 7 |
| A9 | Read-only: no package code changed. | Run: `git diff --stat main...HEAD -- Runtime Editor "NativeBridge~" "Samples~" "Tests~" package.json` prints nothing. | no | §2 Out 1 |
| A10 | The rig's existing checks and published numbers still hold. | Run: `CHECK metrics-check`, `CHECK condition-check` and `CHECK voice-check` each exit 0 with every row passing; and the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. | no | regression |
| A11 | The findings page tells the truth. Every figure in Planning~/features/r17-rescore/findings.md appears in a named run's `partial-probe.md` with the command that produced it. No figure pools groups. Every rate states its n and phrase count. Rescues and gains sit beside the wrong-fire rate and are never netted against it. It is labelled TTS-only and provisional, and states the gate was bypassed and the re-score ungated. It states each rate's resolution. It neither declares R17 dead nor alive, nor picks T, nor claims a gain proven. | Agent: an agent that did not write the work reads findings.md against A2-A5's `partial-probe.md` files and this criterion, and reports each claim true or false. | no | §2 In 6; adr-0008; adr-0009; ruling 8 |

Done also holds kernel rule 4's Done term.

## 5. Open questions

1. Whether the truth-scored rows sit in the probe's existing per-group tables or in their own tables beside them. Either meets A2-A5 so long as the contradiction-against-the-final figures stay readable for A6. Settled by the builder.
2. Resolution: groups hold 7 to 36 clips with a would-be fire and at most 15 phrases, so 0/n cannot resolve 1 % (probe findings, Resolution). The findings page states each rate's resolution. Settled by the builder.
3. The design's Boundaries cite the bench's generator truth (audio-bench adr-0006) for the clips' truth labels. That ADR carries speech boundaries; the command truth is the manifest's expected intent and slots, which the generator rendered. This doc reads the truth as the manifest's. Settled here; noted for the lock.

Look-list (not criteria): none.
