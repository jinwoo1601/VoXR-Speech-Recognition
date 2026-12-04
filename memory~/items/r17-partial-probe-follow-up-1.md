---
slug: r17-partial-probe-follow-up-1
kind: deferral
route: untriaged
status: open
checked: 2026-12-04
raised: 2026-12-04; r17-partial-probe landing note
title: With `--paced --condition <id>`, `BenchPartial.Groups` labels the conditioned paced clips `paced 20 ms` with no conditio
---

With `--paced --condition <id>`, `BenchPartial.Groups` labels the conditioned paced clips `paced 20 ms` with no condition id (BenchPartial.cs :279-289), so the group misnames its clips.

From Planning~/features/r17-partial-probe/landing.md of r17-partial-probe.
