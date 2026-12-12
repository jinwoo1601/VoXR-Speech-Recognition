---
slug: r5-assembler-follow-up-1
kind: deferral
route: untriaged
status: open
checked: 2026-12-11
raised: 2026-12-11; r5-assembler landing note
title: The bench's truth-check refuses detector bounds on 3 of the test store's 29 unaltered takes (cease_fire in both sessions
---

The bench's truth-check refuses detector bounds on 3 of the test store's 29 unaltered takes (cease_fire in both sessions ends 36-54 ms before the last -40 dBFS sample; S01 fall_back ends 964 samples past it, 4 over the 960 tolerance), so `bench.sh` refuses a run on an R5 corpus manifest until the bench's truth rule accepts floor-relative human bounds.

From Planning~/features/r5-assembler/landing.md of r5-assembler.
