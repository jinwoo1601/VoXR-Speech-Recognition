---
slug: r5-recorder-scene-follow-up-1
kind: deferral
route: untriaged
status: taken r5-take-overflow
checked: 2026-12-13
raised: 2026-12-13; r5-recorder-scene landing note
title: An overflowed take never completes: once the tap overflows it takes no more samples, and `R5RecorderApp` reads the flags
---

An overflowed take never completes: once the tap overflows it takes no more samples, and `R5RecorderApp` reads the flags only when the take completes or the app leaves, so the take sits in Speaking or Tail until a doff or the system menu cuts it.

From Planning~/features/r5-recorder-scene/landing.md of r5-recorder-scene.
