---
slug: bench-voices-follow-up-4
kind: deferral
route: untriaged
status: taken bench-tidy
checked: 2026-12-02
raised: 2026-12-02; bench-voices landing note
title: Stale `voice/` folder: a hand-run `--bench run` naming a condition, over a stale `voice/` that has no `conditions.json`,
---

Stale `voice/` folder: a hand-run `--bench run` naming a condition, over a stale `voice/` that has no `conditions.json`, stops with a raw FileNotFoundException where a named exit 2 belongs. This cannot happen through `bench.sh`.

From Planning~/features/bench-voices/landing.md of bench-voices.
