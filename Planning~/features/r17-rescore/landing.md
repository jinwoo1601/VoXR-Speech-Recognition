# r17-rescore landing note

**Why.** The r17-partial-probe scored each partial's would-be eager fire against the final path's fire. So a partial that was right where the final path missed (a rescue) counted against R17. The human's G0 ruling made the kill metric the wrong-fire rate against the truth, with rescues reported beside it. This work re-scores the probe's logs that way, per group, for the maintainer's verdict after r17-partial-words. It is ungated and decides nothing.

**What changed.** All of it is under `Planning~/`.
- `ab-rig/BenchPartial.cs`. Each would-be fire is now judged against the clip's manifest truth by the bench's own `JoinedScorer.Classify`, where right means `correct-fire`. Each group's `## Rates` table gains a `## Truth` table beside it, one row per setting. A row gives the wrong-fire rate with its phrase count, the wrong fires the final got right, the rescues, the truth gain (p50/p90, n) and the negative would-be fires apart. The report also gains `## Wrong fires` and `## Rescues` clip lists and an "ungated, does not decide the kill" header line. partial-check gains rows 15-24, one per A1 case plus a table-row toy.
- `r17-rescore/reproduce.py` (A6) and `r17-rescore/truth_tables.py`, which prints the findings tables from the reports.
- `r17-rescore/findings.md`.

**Scope.** Bench only. Nothing under Runtime/, Editor/, NativeBridge~/, Samples~/, Tests~/ or package.json changed. Runs without `--partial-probe` are unchanged.

**Trade-offs.** The existing probe sections stay byte-identical, so A6 can check the reproduction, and the truth tables sit beside them rather than replacing them. The truth gain counts only clips where the final fired the same command as the would-be fire. A final that is also `correct-fire` but differs from the would-be fire only by an extra repeat of an expected slot name would fall outside it. No manifest case repeats a slot name. Whether a parse can is unprobed. The toys exercise the truth at k=1 only. The k≥2 and T settings carry the command through `Consecutive` and `Held`, which are checked by reading and by the real runs, not by a toy.

**What it could break.** Only `--partial-probe` output and `partial-check`. The unflagged `report.md` is cmp-equal to main's.

**How it was proven.** The runs were staged from c618d53.
- A1: partial-check 24/24.
- A2-A5: the four runs exit 0, with truth tables per group (clean 1, grid 14, voices 13, paced 2).
- A6: `135 cells compared, 0 mismatches`.
- A7: all four greps print at least 1 on all four reports.
- A8: the unflagged report is cmp-equal to a detached main worktree's (88fd4cf) once the `- Staged from:` line is dropped.
- A9: the diff on the package paths is empty.
- A10: metrics-check 87/87, condition-check 39/39, voice-check 53/53, DocCheck 66/66 with no `FAIL` line.
- A11: an independent agent judged the page.
- An independent review of the diff gave PASS with no blocking finding. Its non-blocking notes are the k=1-only toys, no missing-slot toy, FinalRight not reported on negative clips, and the gain edge case above.
- The full check is green on the PR head (see the trail's verify row).

**The measured result, briefly.** TTS-only, provisional, ungated. The probe's four contradictions split into 1 wrong fire and 3 rescues. The wrong fire is condition s0.9-snr5, 1/10 at k=1, T=100 ms and T=200 ms: a misheard "disengage" committed cease_fire() against the truth mode_disable(). The rescues are condition s1.0-snr5 2/9 at k=1 and T=100 ms, and voice am_fenrir 1/13. Every other group reads 0 wrong. No negative clip drew a would-be fire. No denominator resolves 1 %.

## Follow-ups

- None.
