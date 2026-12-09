---
id: adr-0012
title: On by default with a switch over opt-in
status: accepted
date: 2026-12-09
topic: sound-alike-matching
---

# On by default with a switch over opt-in

## The fork

How sound-alike matching behaves when a consumer updates VoXR: on, or off until the consumer opts in.

## Options considered

- **(A) On by default, a recogniser setting turns it off:** everyone hit by #219 is fixed on update; it only adds matches where nothing or only a twin matched, and an exact match still wins a tie.
- **(B) Off, opt-in:** no change on update, but #219-type failures stay until each consumer finds the switch.

## The decision

A: on by default on update, with a recogniser switch that turns it off.

## Why the rejected options lost

- **(B)** lost because the failures are silent (nothing fires) and a consumer can't tell why. It would win if the bench showed new wrong fires from the built-in pairs.

## Consequences

- A behaviour change in a minor release, recorded under CHANGELOG `[Unreleased]` and called out.
- Switched off, it must reproduce today's results exactly.
- The requirements must prove that no wrong fire is added on VoXR's own corpus.

## Status

Accepted on 2026-12-09 by the human's words, quoted: "On, with a switch (Recommended)".
