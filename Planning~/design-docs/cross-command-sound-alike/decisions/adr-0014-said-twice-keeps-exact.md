---
id: adr-0014
title: Said twice keeps the exact extraction over leaving it documented
status: accepted
date: 2026-12-10
topic: cross-command-sound-alike
---

# Said twice keeps the exact extraction over leaving it documented

## The fork

The said-twice shape: with `set {b}`, b one or two words wide, beside `switch to weapons`, the extraction through pairs returns an intent twice where the exact one returns it once ("set to three set three" gives b = "two three" and then b = "three"), and per-intent debounce then fires the fragment's value "two three" instead of "three". No command is lost, so adr-0013's rule alone misses it.

## Options considered

- **(1) Cover it:** keep the exact extraction when the extraction through pairs returns an intent more times than the exact one, and the exact one returns it at least once. With adr-0013 this folds into one rule: every intent the exact extraction returns must appear exactly as many times. It is cheap once adr-0013's two extractions exist, and narrow: a rescue of an intent silent switched off is never reverted.
- **(2) Leave it documented:** it loses no command, it was seen in 28 of 120,000 fuzz rows, and a fragment of a different intent cannot be told from a rescue.

## The decision

Option 1: cover it. The exact extraction is kept when the extraction through pairs returns an intent more times than the exact one does, and the exact one returns it at least once.

## Why the rejected options lost

- **(2)** lost because under debounce the game receives a value it never received switched off, which is a changed value on a command that fired switched off, the thing the sound-alike work counted as wrong. It would win if the folded rule proved to revert real rescues. For example, a speaker who genuinely says the same intent twice with a swap in the first: under debounce only one fires either way, and the rule picks the later one, the restart.

## Consequences

- The fragment-of-another-intent form stays documented, since it adds an intent the exact extraction lacks and cannot be told from a rescue.
- A self-correction gives the later command's value.
- It shares adr-0013's trigger and cost.

## Status

Accepted on 2026-12-10 by the human's words, quoted: "Cover it (Recommended)".
