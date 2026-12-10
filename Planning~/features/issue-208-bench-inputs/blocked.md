# BLOCKED: issue-208-bench-inputs, A5 clause 3

The build is done and proven except for one clause of one criterion. That clause, as locked, contradicts the bench's own self-check, so the human rules on it.

## The criterion

A5, its third clause (`requirements.md` §4): "copy the committed pin with one case's `expectedFinals` altered; `BENCH --pin <that copy> --out .scratch/208/pin-mut` reports that case as a harness mismatch (harness exit 1 in the report), and its `harness.json` names the altered case."

## What happens

Run at d54c845's rig (a563a60 for the bench run; the commits after it change only README.md and a comment), `.scratch/208/final.out`:

- The harness replays the altered pin, exits 1, and `harness.json` names the altered case `approach_target_alpha_one.wav`, its expected finals `["mutated final"]`. That part holds, and it is the `--pin` fix this work makes: before it, the harness ignored `--pin`.
- `--bench run` then compares the dump's finals with the same pin before it scores anything. The comparison fails, and the bench stops with exit 3 and no `report.md`:

```
bench: self-check: case "approach_target_alpha_one.wav": finals expected ["mutated final"], actual ["approach target alpha one"]
bench: self-check failed on 1/52 cases against the pin .../.scratch/208/pin-mut.json: no numbers, no report
```

So "harness exit 1 in the report" cannot hold: no report is written. The stop is the bench-fast-replay self-check (`Bench.cs` FastPrelude), whose contract is "no numbers from a mismatched pin". Making the bench write a report here would break that contract, which this work does not own.

## Options for the human

1. **Rule the clause met by the evidence above (recommended).** The given pin reaches the harness: the harness reports the altered case as a mismatch (exit 1, named in `harness.json`), and the bench refuses to score against that pin, naming the case. That proves the clause's purpose, that the pin given is the pin replayed. Nothing changes in code.
2. Reword the clause: for example, "bench.sh exits 3, naming that case in its self-check line, and its `harness.json` names the altered case". That reopens the requirements for a re-lock.
3. Make the bench write a report on a pin mismatch. That reopens bench-fast-replay's self-check, which is outside this work.

## Everything else

A1, A2, A3, A4, A6, A7 and A8 are proven by runs on the final tree (`.scratch/208/final.out`, `.scratch/208/a8.out`), and A5's first two clauses too. A9 passed by an independent agent. The independent code review blocked on three findings. Two were fixed and re-reviewed (ACCEPT). The third is this clause. The full check is green at d54c845. `landing.md` is written, ready for the landing once the human rules.

## 2026-12-09, after the ruling: the full check cannot run on the pull request's head

The ruling ("Waive it. Land it") is in the trail. Main was taken in, A1 to A8 were rerun green on the merged tree, and pull request https://github.com/jinwoo1601/VoXR-Speech-Recognition/pull/224 is open. Its head, f5815e6, still needs the full check.

The full check stops before any test: `stop: host not at rest: D:/Workspace/VoXR TestGround/Temp/UnityLockfile present` (exit 3, twice, `.scratch/208/full-check-head.log` and `full-check-head2.log`).

- The lockfile is stale. No Unity process has TestGround open: the three running belong to `D:\Workspace\VR FTL-Like 3.trees\arm-consoles`. host_run waited 0 s for its own lock, so no run holds it. The file dates from 07:45 local on 2026-12-10, beside a `Temp/__Backupscenes`, which suggests an Editor session that did not exit cleanly.
- The rest of the host is at rest: `Packages/manifest.json` points at the main checkout, and no tree has a renamed `Tests`.
- Clearing a stale `Temp/UnityLockfile` is recovery step 5 of `Planning~/verification-recipe.md`, the human's act. The build does not delete outside its tree.

The way on: once the lockfile is cleared, the build runs `py "Planning~/host-run/full_check.py" --base main` and meta_check on the pull request's head and reports FINISHED. The last full check, at d54c845 before main was taken in, was green (EditMode 242/242, PlayMode 809/809).
