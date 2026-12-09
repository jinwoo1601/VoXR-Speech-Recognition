---
slug: issue-219
kind: candidate
route: untriaged
status: taken sound-alike-matching
checked: 2026-12-09
raised: 2026-12-08; The Long Burn voxr-main-trial (TLB), GitHub issue #219
title: Inside a spoken number, "two" is decoded as "to" and the number slot fails to match
refs: https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/219
---

From a TLB desktop sitting on 2026-12-03, on `com.jinwoo1601.voxr` 2.0.0. "range to track one two four four" was decoded as `range to track one to four four` (`to` at conf 0.53); `range to track {track}` scored 0.33 against minScore 0.60 and nothing fired, on four of four tries. A consumer can't add a "two" twin inside a number slot: the slot's words come from the decoder.

Directions the issue names: the number-sequence slot takes `to`/`too` as `two` between digit words or after the slot's first digit; or the grammar keeps the sequence constraint inside a number slot so `to` is no candidate there.
