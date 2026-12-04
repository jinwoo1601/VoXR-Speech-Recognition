---
slug: bench-voices-follow-up-6
kind: deferral
route: untriaged
status: taken bench-tidy
checked: 2026-12-02
raised: 2026-12-02; bench-voices landing note
title: `--out` guard: `BenchVoices.OutCheck` accepts `.scratch` anywhere in the path, which is weaker than `bench.sh`'s `.scrat
---

`--out` guard: `BenchVoices.OutCheck` accepts `.scratch` anywhere in the path, which is weaker than `bench.sh`'s `.scratch/` prefix rule. This is reachable only by calling `--bench voice` directly.

From Planning~/features/bench-voices/landing.md of bench-voices.
