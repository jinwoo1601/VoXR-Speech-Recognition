---
slug: issue-208
kind: candidate
route: untriaged
status: taken issue-208-bench-inputs
checked: 2026-12-09
raised: 2026-12-03; The Long Burn voxr-main-trial (TLB), GitHub issue #208
title: Audio bench can't take a consumer project's grammar or corpus: both are hard-coded
refs: https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/208
---

Found while benching The Long Burn on VoXR main `c800592`. The ab-rig hard-codes the grammar (`Program.cs` `Slots()` :27, `Commands()` :52, guarded against the pin's `grammar` in `Joined.cs`:443-465 and `Bench.cs`:415, :430); `bench.sh` hard-codes the corpus, harness pin and fixtures (:87-89, :130, :142, :147, :151); `Tests~/Fixtures/voices.py` reads only its own `audio/manifest.json` (:60-62). TLB needed a codemod plus a patched copy of ab-rig.

Expected: grammar, manifest, negatives and pin passed in (a grammar JSON or `--manifest` / `--negatives` / `--fixtures` flags) so a consumer can measure a VoXR change on its own commands.
