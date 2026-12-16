---
slug: r17-runtime
kind: deferral
route: feature
status: open
checked: 2026-12-16
raised: 2026-12-04; the human's verdict after r17-partial-words, "Park it until R5. don't start R5 yet"
title: R17 phase 3 (r17-runtime) parked until R5's human-audio corpus; R5 itself not started on the human's word
---

The human's verdict at the end of r17-partial-words (PR #218), 2026-12-04, quoted: "Park it until R5. don't start R5 yet".

R17 is neither kept nor killed. The design's last backlog row, r17-runtime (`Planning~/design-docs/r17-eager-commit/design.md` :140, kind development, depends on r17-partial-words), is not opened. T is not chosen.

Why parked: with partial words on (the confidence gate running), the gated rerun showed 0 wrong fires but no group with more than 3 clips holding a would-be fire, so no group resolves the ~1 % kill line (`Planning~/features/r17-partial-words/findings.md`, "Resolution"); the words-on stream judged 42 non-empty partials against 229 off on the clean set.

Resume: once R5 (the human-audio corpus, next-level ruling shortlist) exists, rerun the gated partial probe on it, then the human's kill-or-keep verdict and T. R5 is not to be started until the human says so.

Related: r17-partial-words-follow-up-1 and -2 bite once r17-runtime turns the switch on.

The human, 2026-12-16, after the R5 pilot (one speaker, 16 phrases) and the campaign rescoped to one speaker: "R17 waits on 30 phrases". The resume is the gated partial probe rerun on the R5 campaign once its 30 phrases are recorded (work r5-campaign), not on the pilot's 16.
