---
type: requirements
work: bench-ab-report
status: locked
locked: "2026-12-02, the human: \"Lock it\""
sources:
  - Planning~/design-docs/audio-bench.md (locked at G1 2026-11-08, PR #197; §6 row `bench-ab-report`)
  - Planning~/design-docs/audio-bench/decisions/adr-0008-report-and-stop.md (also adr-0001, adr-0003, adr-0004, adr-0007)
  - Planning~/research/2026-09-05-next-level/research/R6-evaluation-methodology.md Tier 3 (:360-375), :198, :337 of I3
  - "the human's G0 words, 2026-12-02: \"Yes\""
  - the human's requirements rulings of 2026-12-02 (trail rows at 20:35Z and 20:45Z)
---

# bench-ab-report requirements

## 1. Why

This work is for the maintainer measuring a Phase D change (R17, R12, R22, R41, R30) on the desktop audio bench. The four merged bench features give one configuration's numbers per run. Fast mode gives accuracy and the audio-time part of latency. Paced mode gives the wall-clock compute part and the real-time factor, from a single run whose spread is not measured. Conditions and voices are the other two. Nothing yet compares two configurations. The design's backlog row (§6) is: "Paired A/B runs, interleaved and repeated; p50/p90/p99 per stage; McNemar flips; report and stop (adr-0008)." bench-paced-mode left repeats and run-to-run spread to this work (its R1). bench-voices left the significance tests here (its §7 / F6; its locked §2 Out 3).

The design names three defences against machine noise: A and B run interleaved, on one machine, in one session, repeated; the compute part is reported with its spread; wall numbers are never compared across machines (design §3). adr-0008 says the bench reports paired A-vs-B comparisons: p50/p90/p99 per stage, never means; accuracy flips with McNemar; curves per condition. A TTS result can stop a change as a regression, but never ranks decoders and never proves a gain until R5 human audio exists. It is never a verification gate.

The thing protected when a tradeoff forces a cut: the comparison is paired and honest. It has the same audio and the same seed, both full configs named, no pooling across conditions or voices, latency and accuracy side by side and never combined into one score (joined-rig adr-0003), and no verdict that claims a gain.

The work entered at requirements, kind development, on the human's word "Yes" (2026-12-02). The human's requirements rulings of 2026-12-02 are quoted in §2 and §5.

## 2. Scope

- In:
  1. The stop rule (the human's ruling R1, "R6 guardrails flag (Recommended)"). The A/B report prints `verdict: STOP` with its reasons when any of these holds, and otherwise `verdict: no regression found`:
     - (a) B is worse than A by McNemar: at least 6 discordant cases, exact two-sided p < 0.05, and b > c, where b counts A right / B wrong and c counts A wrong / B right;
     - (b) B has more false fires on the negative set than A;
     - (c) B's p90 audio-time command-event latency is higher than A's.

     The compute part takes no flag, because it carries desktop noise. The A/B exits 0 whichever verdict it prints. These are R6 Tier 3's guardrails (R6 :367-372).
  2. What an arm varies (the human's ruling R2, "Existing flags only (Recommended)"). An arm varies only `bench.sh`'s existing configuration flags: `--ref` (the C# recogniser staged from a git ref), `--buffer`/`--window`, `--profile`, `--mode`, `--gain` and `--pin`. Both arms use the same vosk model and the same native harness build.
  3. The A/B entry point, `Planning~/features/coverage-in-selection/ab-rig/bench-ab.sh`. The architecture may name it otherwise; the criteria then read with that name. It takes:
     - `--a "<arm flags>"` and `--b "<arm flags>"`, each a quoted list of the arm flags in item 2;
     - the shared flags `--out <dir under .scratch/>`, `--repeats N`, `--paced`, `--condition <name|grid> --seed S`, `--voices <list|all>` and `--audio-root`. These apply to both arms alike. An arm string naming any of them is refused with exit 2.

     The existing `bench.sh` refusals carry over: `--paced` with `--condition grid` is refused, and `--paced` with `--voices` is refused (adr-0003).
  4. Pairing. Both arms run on the same audio. Each run uses the same seed and the same conditioned and voiced audio, so a conditioned or voiced clip is byte-identical across arms.
  5. Interleaving and repeats.
     - Repeat k runs A then B for odd k, and B then A for even k.
     - `--repeats` defaults to 3 with `--paced` and to 1 without it. With `--paced`, N must be at least 2, since spread needs two. The count is provisional → the tuning pass.
     - Each run writes to `<out>/<arm>-r<k>/` (for example `<out>/A-r1/`) and keeps its own `report.md`.
     - The A/B report, `<out>/ab-report.md`, lists each run with its arm, repeat, start wall time and exit.
  6. The determinism self-check. Fast mode is deterministic (design §3). In each repeat after the first, an arm's fast-mode per-case results must equal its first repeat's. If they differ, the A/B gives no comparison, names the arm, repeat and case, and exits non-zero.
  7. An arm's failure. If any run of either arm stops (for example the pinned-transcript self-check, or the matched-chunk split self-check), the A/B gives no comparison and writes no `ab-report.md`. It names the arm and repeat, and exits with that run's exit code.
  8. Accuracy, paired. Per case, "correct" is correct-fire with the right slots, or correct-no-fire (R6's SemAcc). The report gives:
     - b, c, and the exact binomial two-sided p;
     - below 6 discordant cases, `too few discordant cases to test (n < 6)` and no p (R6 :369).

     McNemar runs per condition and per voice, never pooled across them, and each states its n in cases or phrases (R6 :198; design §3, pseudo-replication). The clean reference's 52 cases are their own block. Negative-set false fires are reported per arm, apart from the positive set and never netted (adr-0007). A clean run, with no condition and no voices, scores no negative set; there the report says `false fires: not measured (no negative set in a clean run)`, and guardrail (b) reads `not measured`.
  9. Latency, per stage: first partial, final = endpoint, and command event.
     - Per arm: the p50, p90 and p99 of the audio-time part, with n. The percentiles use the nearest-rank method, and the report states it. No mean is given.
     - In paced runs, also per arm: the wall offset, the compute part and the real-time factor, over cases × repeats, each with n.
     - The paired per-case difference B − A, as p50/p90/p99 over the cases that fire in both arms, with n.
     - The compute part's run-to-run spread: per arm and stage, the min–max across repeats of each repeat's p50.
     - Guardrail (c) compares the arms' p90 audio-time command-event latency over the cases that fire in both arms.
     - Everything is per condition and per voice, never pooled.
  10. The report header.
      - Each arm's full config, and the fields where A and B differ, or `A and B identical (A/A run)`.
      - The seed, condition and voices.
      - The machine.
      - The run order.

      The labels: TTS-only; provisional; "can stop a change as a regression, never proves a gain, never ranks decoders (adr-0008)"; the compute part desktop-only; wall numbers never comparable across machines. The verdict line never says gain, better or improved. When c > b significantly, the report shows the flips and p, keeps `no regression found`, and notes that a TTS result never proves a gain.
  11. Never a gate. No check in the project's fast or full check runs the A/B. A `bench.sh` run without the A/B gives a report byte-identical to `main`'s, once the line beginning `Staged from:` is dropped from both, for a fast run and for a `--condition grid --seed 7` run.
  12. Untouched: `NativeBridge~/`, `Runtime/`, `Tests~/Fixtures/audio` and `NativeBridge~/harness/expectations.json`. A change found needed there is a scope stop. The desktop harness still passes 52/52.
- Out:
  1. A per-arm model or native build — R41's own work (R2).
  2. Bootstrap confidence intervals and MAPSSWE (R6 Tier 3 steps 4–5). They are not in the backlog row; they are later work, once R5 human audio exists.
  3. Tuning the repeat count, the percentiles and McNemar's minimum of 6 — the tuning pass.
  4. Each Phase D item's kill threshold — that item's own design (adr-0008).
  5. Ranking decoders, proving a gain, and being a verification gate — the design's non-goals (C12, adr-0008).
  6. Paced voices and a paced grid — refused (adr-0003).
  7. Comparing wall numbers across machines — never.
  8. The R5 and R4 corpora — human recording.
- Depends on: none outstanding. `bench-paced-mode` (PR #199), `bench-conditions` (PR #201) and `bench-voices` (PR #205) are merged.

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `AB` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench-ab.sh"`; `BENCH` for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`. Each criterion is proven at G2 on the tree that lands.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Known values: the statistics and the stop rule give their stated values on hand-computed toys. McNemar b=5, c=0 gives p = 0.0625 and no stop; b=6, c=0 gives p = 0.03125 and a stop; b+c=5 gives `too few discordant cases`. Nearest-rank p50/p90/p99 on a stated list give their hand-computed values. Each of guardrails (a), (b) and (c) alone gives STOP with its reason, and none gives `no regression found`. c > b significant gives `no regression found` with the no-gain note. | Run: `BENCH`'s stage-and-check route, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/ab/stage recogniser && (cd .scratch/ab/stage && dotnet build -v q --nologo && dotnet run --no-build -- --bench metrics-check)`, exits 0 with every row passing, the new rows included. | no | R1; R6 :369 |
| A2 | An A/A fast run is clean. | Run: `AB --a "--ref WORKTREE" --b "--ref WORKTREE" --out .scratch/ab/aa` exits 0, and its `ab-report.md` shows `A and B identical (A/A run)`, b = 0 and c = 0, every paired B − A audio-time difference 0, and `verdict: no regression found`. | no | design §3; adr-0008 |
| A3 | A known regression is stopped and named, and the A/B still exits 0. | Run: on a throwaway local branch `ab-mutant`, never pushed and deleted after, commit a recogniser change so that one intent present in at least 6 of the 52 cases never fires. Then `AB --a "--ref WORKTREE" --b "--ref ab-mutant" --out .scratch/ab/mut` exits 0, and its `ab-report.md` shows the differing field `ref`, b ≥ 6 and c = 0, and a `verdict: STOP` line naming McNemar. | no | R1; adr-0008 |
| A4 | A conditioned A/B is per condition, on paired audio, never pooled. | Run: `AB --a "--ref WORKTREE" --b "--ref ab-mutant" --condition grid --seed 7 --out .scratch/ab/grid` exits 0. Its report gives, for each of the 12 conditions, McNemar with its n, each arm's negative-set false fires, and the latency percentiles. Every `cond/` WAV of `A-r1` `cmp`s equal to its counterpart in `B-r1`. | no | adr-0004, adr-0007; design §3 |
| A5 | A voiced A/B is per voice. | Run: `AB --a "--ref WORKTREE" --b "--ref WORKTREE" --voices all --out .scratch/ab/voices` exits 0, with McNemar and the false fires given per voice, each with its n. If Kokoro is not provisioned, the report says `voices: baseline only — Kokoro not provisioned`, as `bench.sh` does. | no | bench-voices §7 / F6; adr-0005 |
| A6 | A paced A/B repeats, interleaves and reports the spread. | Run: `AB --a "--ref WORKTREE" --b "--ref WORKTREE" --paced --out .scratch/ab/paced` exits 0 with the default of 3 repeats. Its report shows the six runs in the order A B, B A, A B with their start times; per arm and stage, the audio-time part, the wall offset and the compute part, each as p50/p90/p99 with n; each arm's real-time factor; the compute part's min–max spread across repeats; and the desktop-only and never-across-machines labels. The wall time is recorded; there is no budget. | no | adr-0001, adr-0003; design §3; bench-paced-mode R1 |
| A7 | A failing arm stops the comparison. | Run: copy `NativeBridge~/harness/expectations.json` to `.scratch/ab/pin-mut.json` and alter one case's expected finals. Then `AB --a "--ref WORKTREE" --b "--pin .scratch/ab/pin-mut.json" --out .scratch/ab/fail` exits 3, names arm B and repeat 1, and writes no `ab-report.md`. | no | adr-0003 |
| A8 | Bad input is refused. | Run, each exiting 2 with the reason: `AB --a "--ref WORKTREE"` with no `--b`; `AB --a "--out .scratch/x" --b "" --out .scratch/ab/bad`, an arm naming a shared flag; `AB --a "" --b "" --paced --repeats 1 --out .scratch/ab/bad`; and `AB --a "" --b "" --paced --condition grid --seed 7 --out .scratch/ab/bad`, which names adr-0003. | no | §2 In 3 |
| A9 | The report is honest: nothing pooled, every figure with its n, no mean, no combined score, no claimed gain, every header field and label present. | Agent: an agent that did not write the code reads the `ab-report.md` of A3, A4 and A6 against this doc's §1, §2 In 8–10, adr-0008 and joined-rig adr-0003. It names any figure pooled across conditions or voices; any percentile or rate without its n; any mean; any combined latency-and-accuracy score; any wording that claims a gain or ranks the arms; and any missing header field or label. | no | adr-0008; design §3 |
| A10 | Single runs are unchanged, and the A/B is no gate. | Run: `BENCH --out .scratch/ab/base-fast` and `BENCH --condition grid --seed 7 --out .scratch/ab/base-grid`, in this tree and in a `git worktree` of `main`; each pair of `report.md` files `cmp` equal once the line beginning `Staged from:` is dropped from both. `grep -rln -e bench-ab -e 'bench\.sh' Planning~/host-run/` prints nothing. | no | adr-0008; bench-voices A3's mask |
| A11 | The bridge, the pins and the fixtures are untouched, and the desktop harness still passes 52/52. | Run: `git diff --stat main...HEAD -- NativeBridge~ Runtime Tests~/Fixtures/audio` prints nothing; `(cd NativeBridge~ && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default --fixtures "../Tests~/Fixtures/audio/tts" --manifest harness/expectations.json)` prints `passed 52 / total 52`. | no | design §4 |
| A12 | The parser rig's published numbers still hold. | Run: the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. | no | Planning~/verification-recipe.md, DocCheck |

The full check (`py "Planning~/host-run/full_check.py" --base main` with `meta_check.py`) runs on the landing tree. Since only `Planning~/` rig files change, it skips the native and samples gates, and it builds no rig, so the rig's criteria are proven by the runs above.

Done also holds kernel rule 4's Done term.

## 5. Open questions

Ruled by the human, 2026-12-02T20:35Z, in this session:

- R1 — the stop rule: "R6 guardrails flag (Recommended)". The report prints `verdict: STOP` with its reasons on guardrail (a), (b) or (c) of §2 In 1, and otherwise `verdict: no regression found`; the compute part takes no flag; the A/B exits 0 either way.
- R2 — what an arm varies: "Existing flags only (Recommended)". An arm varies only `bench.sh`'s existing configuration flags; both arms use the same vosk model and native harness build; a per-arm model is left to R41's own work.

Ruled by the human, 2026-12-02T20:45Z, in this session:

- R3 — `--pin`: "--pin is an arm flag." It joins R2's list (§2 In 2), and A7 fails one arm by its pin.

For the builder, settled by trying:

- The wall time of a default paced A/B, measured. It is about six runs of fast mode plus two real-speed passes each; no budget is ruled.
- Whether fast mode stays deterministic across separate stagings of the same ref. If it does not, A2 and the determinism self-check cannot hold: a stop for the human's ruling, never a removed check.
- Which intent and which recogniser edit make A3's throwaway mutant, recorded in `architecture.md`.
