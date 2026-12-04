---
slug: bench-tidy-follow-up-1
kind: deferral
route: untriaged
status: open
checked: 2026-12-04
raised: 2026-12-04; bench-tidy landing note
title: Rig toys voice 49-50 and condition 57 call `Path.Combine(BenchConditions.TreeRoot(), ...)`. Run from a stage outside any
---

Rig toys voice 49-50 and condition 57 call `Path.Combine(BenchConditions.TreeRoot(), ...)`. Run from a stage outside any git tree, TreeRoot is null, and the check verb dies with ArgumentNullException instead of printing FAIL rows.

From Planning~/features/bench-tidy/landing.md of bench-tidy.
