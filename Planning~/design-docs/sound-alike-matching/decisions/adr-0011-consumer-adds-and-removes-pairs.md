---
id: adr-0011
title: Consumer adds and removes pairs over a fixed built-in table
status: accepted
date: 2026-12-09
topic: sound-alike-matching
---

# Consumer adds and removes pairs over a fixed built-in table

## The fork

Whether a consumer can change the table of sound-alike pairs. It had to be decided here because adr-0010 leaves the near-sound-alike pairs out of the built-in table.

## Options considered

- **(A) Built-in pairs plus consumer additions and switch-offs:** a consumer adds the pairs its own grammar and voices need and switches off a built-in pair that misfires.
- **(B) One fixed table, only on or off:** the simplest, but a missing pair waits for a VoXR release.

## The decision

A: a consumer can add pairs and switch off any built-in pair.

## Why the rejected options lost

- **(B)** lost because adr-0010 leaves the near pairs to consumers, and a misfiring built-in pair could only be fixed by turning everything off. It would win only if the table were complete for every grammar.

## Consequences

- Pairs are directed, for the reasons in the design's model: near-sound-alikes are one-way in the evidence, and transitivity is unsafe.
- A declaration format and its validation are needed; both are the requirements'.
- Pairs a consumer adds are live only where both words are in its grammar.
- The debug window and the grammar validator show the live set, so additions are visible.

## Status

Accepted on 2026-12-09 by the human's words, quoted: "Add and remove (Recommended)".
