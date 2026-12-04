---
slug: r17-partial-probe
kind: feature
route: feature
status: taken r17-partial-probe
checked: 2026-12-04
raised: 2026-12-04; VoXR main session, the human's "Merged start next" on the proposal to open R17's measurement step first
title: R17 instrument first: measure how often a partial's would-be eager commit is contradicted by the final
refs: Planning~/research/2026-09-05-next-level/05-rulings.md :73-75, :123; 03-critique-and-ranking.md :191, :238
---

R17 (eager-commit on partials) is ruled "instrument first" (`05-rulings.md` :123, ruling 8 at :73-75). Its kill criterion: a partial-vs-final contradiction rate above ~1 % at the chosen stability setting, or any double-fire in the commit-watermark tests (`03-critique-and-ranking.md` :238).

This item is the measurement only, no package behaviour change: log, per case, every partial and the `TryEagerCommit` verdict it would have produced, and compare it with the final's verdict ("read-only, no package code", :238). The audio bench (fast and paced modes, conditions, 12 Kokoro voices, A/B report) is the natural host. Partials carry text only today; whether word-level partials (`set_partial_words`) are needed to measure at all is for the requirements. The rate also becomes the evidence any future R37 reopening must cite (`05-rulings.md` :75). Note PR #213 (partial-holds-tail) now reads partials in every build to hold the buffer; nothing fires on partials.
