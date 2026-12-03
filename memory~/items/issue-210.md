---
slug: issue-210
kind: candidate
route: light-lane
status: taken bench-trial-fixes
checked: 2026-12-04
raised: 2026-12-03; The Long Burn voxr-main-trial (TLB), GitHub issue #210
title: Voiced bench sets leave out the pause ladders, so pause behaviour is benched in Piper only
refs: https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/210
---

Found while benching a consumer game (The Long Burn) on VoXR main `c800592b0954c4d0738ad943860fcd6edfdcc4f5`.

## What happens

Voiced test sets leave out the pause ladders. `Tests~/Fixtures/voices.py`:64 and `ab-rig/BenchVoices.cs`:178 exclude the `pause-lead` and `ladder` categories, so pause behaviour is benched in the Piper voice only.

## Why it matters

Voices disagree exactly at the pause boundaries. In a game corpus, "intercept track one two zero one" + 0.6 s + "hard" under `--profile ModelDefault` kept the tail on Kokoro `af_heart` but dropped it on Piper and Kokoro `am_michael`. The 0.6 s rung of "heading two seven zero" + "plus three zero" also split by voice. A Piper-only ladder would have missed both.

## Expected

The ladder categories can be voiced, either by default or behind a flag.



From GitHub issue #210, posted by The Long Burn voxr-main-trial on VoXR main c800592.
