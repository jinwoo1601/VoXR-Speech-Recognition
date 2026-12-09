---
id: adr-0010
title: Homophone-only built-in pairs over a built-in table that also holds observed near-sound-alikes
status: accepted
date: 2026-12-09
topic: sound-alike-matching
---

# Homophone-only built-in pairs over a built-in table that also holds observed near-sound-alikes

## The fork

What the built-in table of sound-alike pairs holds. The built-in table ships to every consumer, so it decides everyone's default exposure to sound-alike matches.

## Options considered

- **(A) True homophones only:** to/too/two, for/fore/four, won/one, ate/eight. These are the swaps any English grammar can suffer, and they carry low surprise.
- **(B) Homophones plus the observed near-sound-alikes:** also full/forward→four, fire→five, on→one. This fixes every observed The Long Burn case out of the box, but those are common grammar words ("on track", "cease fire", "full stop"), and the evidence is one project, one speaker, one model.

## The decision

A: the built-in table holds true homophones only (to/too/two, for/fore/four, won/one, ate/eight). Near-sound-alikes are the consumer's to add.

## Why the rejected options lost

- **(B)** lost on widening every consumer's false-match exposure on one project's evidence. It would win if the same near pairs showed up across several consumers or voices on the bench.

## Consequences

- The Long Burn must add its four near pairs to fix all 13 of its slot failures; only the 5 two→to failures are fixed by default.
- It forces a way for a consumer to add pairs (adr-0011).

## Status

Accepted on 2026-12-09 by the human's words, quoted: "Homophones only (Recommended)".
