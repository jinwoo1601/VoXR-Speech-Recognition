# BLOCKED - bench-ab-report

2026-12-02T22:10Z. The build is complete and reviewed. The proof runs on the final tree were stopped by the host for low memory, and Claude Code's note on the stop forbids restarting them unasked. So the build waits for the human's word to run them again.

## What happened

- The criteria suite, one background script that runs A2-A8 and A10-A12, then A6 last and alone, started at 2026-12-02T22:00:47Z on tree f49a9d2.
- Claude Code stopped it: "stopped because the system is running low on memory while the session was idle". Its note: "Do not start it again on your own, even if the work seems to need it: memory may still be short. Report what was stopped and why, and start it again only when asked."
- Before the stop, on f49a9d2:
  - A2 exited 0 (91 s).
  - A3 exited 0 (69 s).
  - A4 exited 2: arm B's `stage.sh ab-mutant` stopped after copying 16 files, with no message of its own (`bench.sh: ab-mutant: stage failed`).
  - The same staging of `ab-mutant` had worked in A3 four minutes earlier, and in the first A4 an hour earlier. A process killed under memory pressure would fit that, but it is a guess: nothing proves it without a rerun.
  - A4's `cmp` lines ("differs") are files missing from B-r1's empty `cond/`, not differing bytes.

## Where the work stands

- Built and committed on `worktree-bench-ab-report` (HEAD after f49a9d2 holds docs only).
- Independent review: REJECT on one blocking finding (B1, the paired B - A set). Fixed in f49a9d2. The re-review of the fix: ACCEPT.
- Proven on the final tree f49a9d2:
  - A1: metrics-check 76/76, exit 0.
  - A2 and A3: exit 0.
- Proven on the earlier tree fdb8542, whose code differs from f49a9d2 only in the B - A pairing and two report wordings:
  - A3 and A4: exit 0, with STOP on McNemar (b = 9, c = 0, p = 0.00390625) and 13 blocks.
  - A5: exit 0, 12 voices plus the clean block.
  - The delegate's A/A, the A8 refusals, and the report.md compare against pre-edit runs.
- Not yet run on the final tree: A4, A5, A6, A7, A8, A10, A11, A12, A9 (the agent's read of A3, A4 and A6's reports), and the full check.
- Ready for A10: a worktree of main at `.scratch/ab/main-tree`, built (52/52), with main's two baseline reports already made.

## What resumes it

The human's word to run the suite again, ideally when the machine has memory to spare (other sessions idle). The script is `$CLAUDE_JOB_DIR/tmp/runs-final.sh` (`C:\Users\excal\.claude\jobs\966c83e2\tmp\runs-final.sh`). It takes about 1.5 hours, A6 being about an hour of it, and runs from the tree's root. Then the build runs A9 and the full check, writes the landing note, and opens the pull request.

If a rerun's A4 fails at `ab-mutant: stage failed` again with memory to spare, that is a defect in this build, and the build finds and fixes it.
