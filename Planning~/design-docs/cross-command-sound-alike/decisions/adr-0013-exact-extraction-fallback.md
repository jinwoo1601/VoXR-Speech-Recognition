---
id: adr-0013
title: Exact-extraction fallback over a boundary guard
status: accepted
date: 2026-12-10
topic: cross-command-sound-alike
---

# Exact-extraction fallback over a boundary guard

## The fork

Ruling R4 held the sound-alike landing for the cross-command shapes. Within a pattern the four readings make switched on score no lower than switched off, but across commands a pattern's reading through a pair can take a word another command needed: `set heading {heading}`, heading exactly three words wide, heard as "set heading one two to base now" takes "to" as "two" and `to base now` stops firing; `go now ?to` heard as "go two ahead now" takes "two" and `two ahead now` stops firing. It had to be decided here because it is the design's core rule.

## Options considered

- **(1) Exact-extraction fallback:** the parser also extracts the utterance exactly, as with the switch off, and keeps the exact extraction when the extraction through pairs loses an intent the exact one returns. It buys a structural guarantee and follows the lesson that held in the sound-alike build, "match it both ways, keep the best". It costs an extra extraction and a whole-utterance fallback.
- **(2) Boundary guard:** guard (b) extends past the pattern's end, so a word at a pattern's trailing edge (the last digit of a number run that ends the pattern, or a trailing optional literal) is not taken through a pair when, read exactly, it starts an active pattern. It is local, cheap and explainable.
- **(3) Document only:** today's behaviour stays, already documented in KNOWN_LIMITATIONS.

## The decision

Option 1: the exact-extraction fallback. It commits the design to two extractions, the intent-count comparison, a choice of a whole extraction, an eager gate that holds a buffer whose flush could fall back, and a record of each fallback.

## Why the rejected options lost

- **(2)** lost on the sound-alike trail's 2026-12-09T04:10Z row: both look-ahead fixes at the choice point failed the same gate in opposite directions (2f205b4 under-blocked 51, 7f1befd over-blocked 69), because the outcome depends on what the whole match scores. It also refuses a true trailing digit whenever any pattern starts with that word, even with no command following, and it does not reach the said-twice shape. It would win if the extra extraction's cost mattered on a device budget, or if the fuzz showed fallbacks dropping many rescues.
- **(3)** lost because it leaves R4's shapes and breaks the locked promise "where an exact match existed, it still wins" across commands. It would win only if the fallback proved to cost more rescues than it saves commands.

## Consequences

- An extra extraction on every utterance that triggers it.
- A rescue is dropped in an utterance that also holds a loss, as with the switch off.
- The eager gate must hold buffers that could fall back, which costs latency on them.
- Fallbacks must be visible in the debug record.
- The invariant, every intent the switch-off parse returns returned exactly as many times, gives requirements a run-provable proof.

## Status

Accepted on 2026-12-10 by the human's words, quoted: "Exact fallback (Recommended)".
