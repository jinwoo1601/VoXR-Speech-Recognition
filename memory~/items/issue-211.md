---
slug: issue-211
kind: candidate
route: light-lane
status: taken bench-trial-fixes
checked: 2026-12-04
raised: 2026-12-03; The Long Burn voxr-main-trial (TLB), GitHub issue #211
title: voices.py: one word with no phonemes stops every voice render
refs: https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/211
---

Found while benching a consumer game (The Long Burn) on VoXR main `c800592b0954c4d0738ad943860fcd6edfdcc4f5`.

## What happens

One word with no phonemes stops the whole voice render. `Tests~/Fixtures/voices.py` :205-217 refuses the phrase, and every Kokoro voice then stops.

## Repro

Add a phrase with an acronym the G2P has no entry for, e.g. "set pdc to defensive". voices.py prints `voices: a: "set pdc to defensive": no phonemes for: pdc` and both Kokoro renders stop. (`pdc` is in the vosk model's vocabulary, so the grammar itself is fine.) The workaround was to respell it as "p d c" in the corpus.

## Expected

The phrase is skipped and reported, or a per-phrase respelling or phoneme override is allowed, rather than every voice being refused.



From GitHub issue #211, posted by The Long Burn voxr-main-trial on VoXR main c800592.
