# r17-partial-probe landing note

**Why.** R17 (eager commit on partials) stands or falls on one number: how often a partial's would-be `Commit` is contradicted by the final path. This work measures it, read-only, on the audio bench, so the maintainer can rule on R17 at its own G0 with the rate in hand. Ruling 8 also requires that any reopening of R37 cite this rate.

**What changed.** All of it is under `Planning~/`.
- `bench.sh --partial-probe` writes `partial-probe.md` beside `report.md`. Each non-empty partial is judged by the staged parser's `TryEagerCommit` over the staged buffer's text plus the partial. Each stability setting (k=1,2,3; T=100,200 ms) gives a would-be fire, which is compared with the final path's first fire. Rates come per group with phrase counts, gains (p50/p90, n) sit beside them, and a log row covers every partial.
- The new verb `--bench partial-check` holds 14 toy rows.
- The new file `ab-rig/BenchPartial.cs`.
- In `RunWorld`, an optional partial observer, plus a shared `Timeline(c, d)`.
- `findings.md` gives the rates per setting, per condition and per voice.

**Scope.** Text-only partials. The confidence gate (eager condition 7) is bypassed, and the reports say so. No change under Runtime/, Editor/, NativeBridge~/, Samples~/, Tests~/ or package.json. The probe rules nothing about R17.

**Trade-offs.**
- The probe runs one extra world per clip rather than hooking the scored world. A guard stops the run unless the extra world's fires equal the scored world's, which proves judging mid-world perturbed nothing.
- The headline rate's denominator is positive clips. Negative would-be fires sit in their own column (A3). They are 0 everywhere, so pooling them changes no figure.
- The paced group is unguarded. The paced scoring world runs on the wall clock while the probe runs on audio time. This is disclosed in each report.
- Gains read the final's fire on the 1/90 s frame grid against raw audio time.

**What it could break.** Runs without the flag. `report.md` is cmp-equal to main's. `cases.json` is unchanged and drive-check passes 10/10. The only behaviour change without the flag is that a stale `partial-probe.md` in the out folder is deleted.

**How it was proven.** On fcb1c1a:
- A1: partial-check 14/14.
- A2 to A5: the four probe runs exit 0. The clean run logs 229 rows for 229 non-empty partials. Grid, voices and paced give per-group tables.
- A6: the greps match on all four reports.
- A7: the unflagged `report.md` is cmp-equal to a detached main worktree's.
- A8: the package-path diff is empty.
- A9: metrics-check 87/87, condition-check 39/39, voice-check 53/53, DocCheck 66/66.
- A10: judged by an independent agent.
- The diff got an independent review: PASS, with six non-blocking notes.
- The full check is green on the PR head (see the trail's verify row).

**The measured result, briefly.** Clean: 0/36 at k=1, T=100 ms and T=200 ms, 15 phrases. k=2 and k=3 never fire there. Above ~1 % appear only condition s0.9-snr5 (1/10), condition s1.0-snr5 (2/9, falling to 0/7 at T=200 ms) and voice am_fenrir (1/13). Each is a committing partial later revised, on a clip the final path missed. Pacing at 20 ms gave the same 229 partials as fast mode, not more. TTS-only, provisional.

**Look-list.** `findings.md`, *What the contradictions are*. Every contradiction found is a case the final path missed, so the maintainer may want to weigh how §2 In 4 defines a contradiction before reading the rates as R17's risk.

## Follow-ups

- With `--paced --condition <id>`, `BenchPartial.Groups` labels the conditioned paced clips `paced 20 ms` with no condition id (BenchPartial.cs :279-289), so the group misnames its clips.
