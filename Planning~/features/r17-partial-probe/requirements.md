---
type: requirements
work: r17-partial-probe
status: draft
locked: <set at G1: the date and the human's word, quoted>
sources:
  - "memory~/items/r17-partial-probe.md (raised 2026-12-04, the human's G0 words \"Merged start next\", trail row 2026-12-04T00:41Z)"
  - "Planning~/research/2026-09-05-next-level/05-rulings.md :73-75 (ruling 8), :123"
  - "Planning~/research/2026-09-05-next-level/03-critique-and-ranking.md :191, :238"
  - "Planning~/design-docs/audio-bench.md §4 (the bench hands each item's kill threshold to that item) and adr-0008"
  - "trail rows 2026-12-04T01:20Z (the two requirements decisions)"
---

# r17-partial-probe requirements

## 1. Why

This is for the maintainer, who must decide whether R17 (eager commit on partial results) is worth building. It is also for any future reopening of R37 (speculative execution with retraction); ruling 8 says such a reopening must cite this measured rate.

Today nothing fires on a partial. PR #213 (partial-holds-tail) reads partials in every build, but only to hold the buffer. R17 is the only proposal that removes both dominant timers, the endpointer wait and the buffer window. Its whole case turns on a number nobody has: how often a partial yields a `Commit` verdict that the final contradicts.

The kill criterion, as written in 03-critique :238, quoted: "if that contradiction rate exceeds ~1 % at the chosen stability setting, the proposal is dead and the answer is items 6 plus R16. A second, non-negotiable kill: any double-fire in the commit-watermark tests."

The cheapest experiment named there, quoted: "instrument the harness to log, per fixture, every partial and the `TryEagerCommit` verdict it *would* have produced, and compare against the final's verdict. Read-only, no package code." This work is that measurement only, hosted on the audio bench.

What is protected when a trade-off forces a cut: no package behaviour changes, and no figure is quoted without its n.

## 2. Scope

- In:
  1. A partial probe in the audio bench rig (Planning~/features/coverage-in-selection/ab-rig/), run as `bench.sh ... --partial-probe`. It writes `partial-probe.md` beside the run's `report.md`. For each case, each non-empty partial in the case's timeline is put to the real parser's `TryEagerCommit`. The text is what the real recogniser's buffer holds at that partial's delivery: the buffer's finals, then the partial's tokens. minScore is the run's config, and the word-confidence array is null. It logs, per partial: case, audio time (consumed), text, verdict, and for a Commit the command (intent and slot values).
  2. Text-only partials, as the bridge emits them today (vosk_bridge.cpp :143-145: text only, emitted only when the partial changes). No `set_partial_words`. So eager condition 7 (the minConfidence gate) is bypassed. The report says so in its header, and says a gated rate needs word-level partials (a bridge change, out of scope).
  3. A would-be fire: per case and per stability setting, the first partial-derived Commit that passes the setting. The settings are swept, and none is chosen. They are: k consecutive changed partials whose would-be Commit names the same command, k ∈ {1, 2, 3}; and a hold of T ∈ {100, 200} ms of audio time over which no later partial changes that verdict. k = 1 is no stability gate.
  4. A contradiction: a case whose would-be fire names a command (intent or any slot value) different from the first command the final path fires for that case in the same run, or where the final path fires nothing. Every would-be fire on a negative-set clip is a contradiction. Contradiction rate per setting = contradicted cases ÷ cases with a would-be fire. It is always printed as the fraction with both counts, with the number of distinct phrases in the denominator.
  5. Beside each rate, the gain: audio time from the would-be fire to the final path's command event, p50 and p90 with n, for the agreeing cases. The two axes sit side by side and are never combined into one score (the bench's rule).
  6. Runs: fast mode on the clean reference (all 52 cases); fast mode on the condition grid (seed 7) with the negative set; fast mode with the 12 Kokoro voices; and one paced run on the clean reference, the device-like 20 ms cadence that yields more partials. Rates are given per condition and per voice, never pooled across them. The clean baseline voice is reported on its own.
  7. A findings page, Planning~/features/r17-partial-probe/findings.md. It gives the rates and gains per setting, each figure copied from a named run's `partial-probe.md` with the command that produced it. It is labelled TTS-only and provisional (adr-0008: a TTS number can stop a change, never prove it). It states that the confidence gate was bypassed. It states, per setting, whether the rate is above ~1 % or at/below it. It does not rule R17 dead or alive; that is the maintainer's call at R17's own G0.
  8. Runs without `--partial-probe` are unchanged.
- Out:
  1. Any change under Runtime/, Editor/, NativeBridge~/, Samples~/, Tests~/, or package.json. The probe is read-only (critique :238). A needed change there is a scope stop.
  2. `set_partial_words` and a confidence-gated rate. That is R17's own build, if it survives; owner R17's later work.
  3. The commit watermark and its double-fire tests. That is R17's implementation, not this probe.
  4. R37 and any retraction event. Closed for the cycle (ruling 8).
  5. Choosing the stability setting, and R17's kill verdict. Owner: the maintainer, at R17's G0.
  6. Human (R5) audio. The numbers stay provisional until it exists.
- Depends on: none (bench-fast-replay, bench-conditions, bench-voices, bench-paced-mode and partial-holds-tail are merged).

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `BENCH` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`. `CHECK` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/r17/stage recogniser && (cd .scratch/r17/stage && dotnet build -v q --nologo && dotnet run --no-build -- --bench partial-check)`. The `partial-check` verb's name is fixed here; its toy rows are the builder's to write. Each criterion is proven at G2 on the tree that lands. None is held: no criterion needs the headset, a re-pin, or a listening approval.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Known toys: the probe classifies hand-made timelines as stated. A partial whose buffer text commits X, final fires X → agree. Commits X, final fires Y (other intent, or same intent and another slot value) → contradiction. Commits X, final fires nothing → contradiction. A Commit on a negative clip → contradiction. A partial arriving while the buffer holds an earlier final is judged over that final's text plus the partial's. Empty partials are never judged. k = 2 needs two consecutive changed partials committing the same command. A T = 200 ms hold is broken by a later partial changing the verdict inside 200 ms. | Run: `CHECK` exits 0 with every row passing, each case above a named row. | no | §2 In 1-4 |
| A2 | A clean probe run: every non-empty partial of the 52 cases is logged with case, consumed, text and verdict. Per setting the rate is printed as contradicted/with-fire, with phrase count, beside p50/p90 gain with n. | Run: `BENCH --buffer eager --window 2 --partial-probe --out .scratch/r17/clean` exits 0, and `.scratch/r17/clean/partial-probe.md` holds one log line per non-empty partial in the run's dump and a row per setting (k=1,2,3; T=100,200 ms) in that form. | no | §2 In 1, 3-5 |
| A3 | The grid and the negative set: rates per condition, never pooled. Negative-set would-be fires are counted apart and as contradictions. | Run: `BENCH --buffer eager --window 2 --condition grid --seed 7 --partial-probe --out .scratch/r17/grid` exits 0; its `partial-probe.md` gives each setting's rate per each of the 12 conditions with n, and negative-set would-be fires per condition apart from the positive set. | no | §2 In 4, 6; adr-0007 |
| A4 | Voices: rates per voice, never pooled. | Run: `BENCH --buffer eager --window 2 --voices all --partial-probe --out .scratch/r17/voices` exits 0, and its `partial-probe.md` gives each setting's rate per voice with n (where Kokoro is not provisioned it says `voices: baseline only — Kokoro not provisioned` and the findings page says so). | no | §2 In 6 |
| A5 | Paced: the device-like cadence. | Run: `BENCH --buffer eager --window 2 --paced --partial-probe --out .scratch/r17/paced` exits 0, and its `partial-probe.md` gives the same per-setting rows; the number of non-empty partials logged is printed beside the fast clean run's. | no | §2 In 6 |
| A6 | Honest header: every `partial-probe.md` names the full config, states `TTS-only` and `provisional`, and states the confidence gate (condition 7) was bypassed because partials carry text only. | Run: `grep -c 'TTS-only'`, `grep -c 'provisional'` and `grep -ci 'confidence gate.*bypassed'` on each of A2-A5's `partial-probe.md` each print at least 1. | no | adr-0008; §2 In 2 |
| A7 | Nothing else moves: a run without `--partial-probe` gives the same report as main's. | Run: `BENCH --buffer eager --window 2 --out .scratch/r17/base` here and in a `git worktree` of `main`; the two `report.md` files `cmp` equal once the line beginning `Staged from:` is dropped from both. | no | §2 In 8 |
| A8 | Read-only: no package code changed. | Run: `git diff --stat main...HEAD -- Runtime Editor "NativeBridge~" "Samples~" "Tests~" package.json` prints nothing. | no | §2 Out 1; critique :238 |
| A9 | The rig's existing checks and published numbers still hold. | Run: the `stage.sh` route as `CHECK` but with `--bench metrics-check`, `--bench condition-check` and `--bench voice-check` each exits 0 with every row passing; and the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. | no | regression |
| A10 | The findings page tells the truth. Every figure in Planning~/features/r17-partial-probe/findings.md appears in a named run's `partial-probe.md` with the command that produced it. No figure pools conditions or voices. Every rate states its n. It is labelled TTS-only and provisional. It states the gate was bypassed. Per setting it says whether the rate is above ~1 % or at/below. It neither declares R17 dead nor alive, nor claims a gain is proven. | Agent: an agent that did not write the work reads findings.md against A2-A5's `partial-probe.md` files and this criterion, and reports each claim true or false. | no | §2 In 7; ruling 8; adr-0008 |

Done also holds kernel rule 4's Done term.

## 5. Open questions

1. How the probe reads the buffer's finals at a partial's delivery: from the staged recogniser in the joined rig, or by replaying the case's finals with the run's window. Either must match the recogniser's buffer; A1's toy with an earlier final checks it. Settled by trying.
2. Whether the harness dump already carries every partial, not only the first. If it drops some, the rig gains the field under Planning~/ only; the harness and bridge stay unchanged, and a needed bridge change is a scope stop. Settled by trying.
3. Statistical resolution. 1 % cannot be resolved on the clean 52 alone (one contradiction is ~1.9 %). The grid and voices runs widen the denominator, but significance stays counted per phrase (R6-evaluation-methodology :198). The findings page states the resolution each rate has. Settled by the builder.

Look-list (not criteria): none.
