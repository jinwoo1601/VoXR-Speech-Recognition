---
slug: bench-voices-follow-up-5
kind: deferral
route: untriaged
status: taken bench-tidy
checked: 2026-12-02
raised: 2026-12-02; bench-voices landing note
title: Speed check precision: `voices.py`'s `unstable` sums in numpy's order, so a sample exactly at the floor can be judged di
---

Speed check precision: `voices.py`'s `unstable` sums in numpy's order, so a sample exactly at the floor can be judged differently from the rig's sequential C# sum. The result is an extra re-synthesis, or a crossed run's named exit 2. The independent review found it harmless on today's cache.

From Planning~/features/bench-voices/landing.md of bench-voices.
