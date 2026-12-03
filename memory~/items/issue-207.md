---
slug: issue-207
kind: candidate
route: feature
status: taken partial-holds-tail
checked: 2026-12-04
raised: 2026-12-03; The Long Burn voxr-main-trial (TLB), GitHub issue #207
title: Partial results never extend the utterance buffer or prefix hold, so a tail already started is cut off
refs: https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/207
---

**Found while trialing VoXR main `c800592b0954c4d0738ad943860fcd6edfdcc4f5` in a consumer game (The Long Burn), on the desktop bench (fast mode, joined rig, real native bridge).** The same logic is in v2.0.0 (`VoxrCommandRecogniser.cs` :536, :581, :605, :1331-1334 of the 2.0.0 package), so this is not a regression. But c800592's `Responsive` endpointer default finalises the head of an order sooner, which makes it more frequent.

## What happens

A command with an optional tail is armed for the prefix hold when the head's **final** arrives. The tail's **partial** then arrives inside the hold, but nothing reads it, so the head fires alone. The tail's final lands afterwards and no longer completes anything. The same thing loses a whole order that waits the full `bufferWindow`: the window runs from the last final, so a tail the speaker has already started but that finalises after the window is dropped.

## Repro (bench trace, arm `--profile Responsive`, Kokoro `af_heart`)

Grammar has `intercept track {track} {burn_level}` and `intercept track {track}`. Recogniser: `bufferWindow` 2, `eagerFlushOnCompleteMatch` on, `prefixHoldSeconds` 0.6, `minScore` 0.6, `minConfidence` 0.3, `coverageWeight` 1. Clip: "intercept track one two zero one" + 0.6 s pause + "hard".

```
result final   audio 3.072  "intercept track one two zero one"
result partial audio 3.328  "ahead"
result partial audio 3.584  "hard"
fire           frame 3.689  intercept_target(track=one two zero one)   <- tail dropped
result final   audio 4.267  "hard"
```

A second case, which waits the full window (`make range {range} clicks track {track}`, head "make range fifteen clicks" scores 0.500 < minScore). Piper, 0.8 s pause before "track one two four four": head final 2.560 s, partial "track" 3.072 s, window closes 4.560 s, tail final 4.779 s, **nothing fires**. So a 0.8 s pause loses the order under a 2 s window.

Across 3 voices × 5 pauses (0.3-1.0 s) × 3 tail orders, optional tails are dropped from about 0.6 s of pause, and `make range` is lost entirely from 0.8 s, under both `ModelDefault` and `Responsive`.

## Where (at c800592)

- `Runtime/Commands/VoxrCommandRecogniser.cs`: `OnPartialResult` is subscribed only under `UNITY_EDITOR` (:535-537, :616-618), and `HandlePartialResult` (:1923-1926) only stores `LastPartialResult`. The buffer is appended only from `HandleResult` (:694). `Update` flushes on the buffer's clock (:649-650) with `EffectiveBufferWindow` (:718-721).
- `Runtime/Commands/UtteranceBuffer.cs`: the clock is set on append (:59) and checked at :159-161.

## Why it reads as a bug, not a limitation

`Documentation~/command-recognition.md:321` says a held match "fires ~0.6s after the speaker stops" and that "the continuation lands well inside 0.6s". Here the continuation's partial does land inside the hold, but only its final counts. `KNOWN_LIMITATIONS.md` (:1009-1020) covers a pause longer than `bufferWindow`, not a tail already being spoken when the window or hold closes.

## Expected

Speech still in progress, meaning a non-empty partial that arrives after the buffer's last final, keeps the buffer open (or re-arms the hold) until its final arrives, on device as well as in the Editor.



From GitHub issue #207, posted by The Long Burn voxr-main-trial on VoXR main c800592.
