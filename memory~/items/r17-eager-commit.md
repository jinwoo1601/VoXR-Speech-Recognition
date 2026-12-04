---
slug: r17-eager-commit
kind: feature
route: design-branch
status: taken r17-eager-commit
checked: 2026-12-04
raised: 2026-12-04; VoXR main session, the human's "Agreed" on the R17 kill-metric proposal after r17-partial-probe (PR #215)
title: R17 eager commit on partials: design, with the kill metric judged against the truth, rescues reported beside it
refs: Planning~/features/r17-partial-probe/findings.md; Planning~/research/2026-09-05-next-level/05-rulings.md :73-75, :123; 03-critique-and-ranking.md :191, :238
---

R17 (eager commit on partials: `set_partial_words`, a stability gate, a commit watermark; `03-critique-and-ranking.md` :191, :238) enters at design after its instrument, r17-partial-probe (PR #215), landed.

The human's ruling, 2026-12-04, in the VoXR main session. The main session asked "Should an early commit count against R17 when the final result would also have gotten that command wrong?" The human answered "Explain further", then "Agreed" to this proposal:

- R17's kill metric is measured against the truth (what the speaker said), not against the final: the **wrong-fire rate**, early commits that fire a command the speaker did not say. Kill R17 if it exceeds ~1 %.
- **Rescues**, early commits that fire the right command where the final path misses, are reported beside it as a gain. They are never counted against R17.
- The first step is to re-score the probe's existing partial logs on that metric, and to add the confidence gate (eager condition 7, bypassed in the probe because partials carry text only) once partials carry word-level data.

This replaces the reading of "contradiction" in the probe's §2 In 4 for R17's decision. The probe's own requirements stay as locked.

The probe's evidence (findings.md, "What the contradictions are"; TTS-only, provisional):
- Clean: 0/36 contradictions at k=1, T=100 and 200 ms; k=2 and k=3 never fire.
- All four contradictions are clips the final path missed:
  - Three are rescues: enable_all on am_fenrir, enable_all at s1.0-snr5 and disable_all at s1.0-snr5. The partial committed the clip's command, then was revised.
  - One is a wrong fire: disable_all at s0.9-snr5, where the partial "disengage" committed `cease_fire()`.
- On the agreed metric: wrong fires are 0 on clean audio and 1/10 at s0.9-snr5. The decision turns on heavy noise.
- No partial committed a wrong command where the final would have fired the right one.

Constraints carried: ruling 8 (`05-rulings.md` :73-75), R37 closed for the cycle, and its future reopening must cite this rate. There must be no double-fire under the commit watermark (a non-negotiable kill, :238). PR #213 (partial-holds-tail) already reads partials in every build to hold the buffer, and nothing fires on partials today.
