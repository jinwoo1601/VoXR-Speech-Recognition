---
slug: issue-209
kind: candidate
route: light-lane
status: taken bench-trial-fixes
checked: 2026-12-04
raised: 2026-12-03; The Long Burn voxr-main-trial (TLB), GitHub issue #209
title: Bench cases.json and report.md don't record which command fired on a wrong or false fire
refs: https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/209
---

Found while benching a consumer game (The Long Burn) on VoXR main `c800592b0954c4d0738ad943860fcd6edfdcc4f5`.

## What happens

`cases.json` and `report.md` record each case's class and fire count, but not **what** fired. `ab-rig/BenchAb.cs` :137 and :139 write only the class and count. The fired command, `Primary` (`JoinedScorer.cs` :40-41, :80-87), is never written out. A `wrong-intent`, `wrong-slots` or `false-fire` row therefore can't say which sibling or which slots won.

## Repro

Run the bench on a corpus where one case fires the wrong intent. For example, the near-miss "orient to heading two seven zero plus three zero" fires `orient_to_heading`. The report shows `false-fire` with no intent or slots.

## Expected

The fired intent and slots (and any extra fires) are written per case to `cases.json`, and shown on non-correct rows in `report.md`. The workaround was a `trace.jsonl` writer added to a copy of `Bench.cs`.



From GitHub issue #209, posted by The Long Burn voxr-main-trial on VoXR main c800592.
