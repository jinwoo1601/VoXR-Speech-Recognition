---
type: system
topic: cross-command-sound-alike
status: locked
locked: 2026-12-10 "lock it"
updated: 2026-12-10
sources:
  - memory~/items/sound-alike-matching-follow-up-1.md (the human at G0, 2026-12-10: "Cross command design as new work")
  - Planning~/features/sound-alike-matching/blocked.md (ruling R4, 2026-12-09: "Needs a design first")
  - Planning~/features/sound-alike-matching/landing.md
  - Planning~/design-docs/sound-alike-matching/design.md
  - KNOWN_LIMITATIONS.md (entry "A sound-alike beside a number slot is read by a fixed rule, not by what was meant")
  - decisions/adr-0013-exact-extraction-fallback.md
  - decisions/adr-0014-said-twice-keeps-exact.md
---

# Cross-command sound-alike design

This is the rule that stops a sound-alike reading of one command from costing another command in the same utterance. The goal is the deferred item `sound-alike-matching-follow-up-1`, raised by the sound-alike landing: the human held that landing for a cross-command design (ruling R4, "Needs a design first", 2026-12-09), then let it land with this design as follow-up work, and named the work at G0 on 2026-12-10 ("Cross command design as new work"). Sound-alike matching (`Planning~/design-docs/sound-alike-matching/design.md`, adr-0010 to adr-0012, landed in PR #222) matches a heard word as the written word it sounds like; within one pattern, a pattern that took a pair is read up to four ways and the best admitted reading is kept, so within a single pattern switching it on never scores lower than switching it off. Across commands it does not hold: a pattern's reading through a pair can take a word another command needed. The one constraint that shapes the rest: carry the locked promise "where an exact match existed, it still wins" across commands in one utterance, without changing anything within a pattern. The four readings, the guards, scoring, the selection keys, the live pairs and the decoder grammar all stay as they are.

> **What's decided.** When sound-alike matching is on, the parser can also extract the utterance exactly, as with the switch off, and keeps the exact extraction whenever the extraction through pairs does not return every intent the exact extraction returns, exactly as many times; otherwise the extraction through pairs stands, and it may add intents the exact one lacks. The eager gate holds a buffer whose flush could still fall back, and no new setting is added. A number is provisional unless a source outside the project sets it.

## The model

- **Two extractions.** The extraction through pairs is sequential extraction as it is with the switch on, each pattern read up to four ways. The exact extraction is sequential extraction with no pair live, which is what the switch off returns. Sequential extraction yields commands left to right: each round picks a winner by the selection keys (earliest start first, then score, and the rest) and restarts after the winner's span.
- **When the exact extraction runs.** It runs whenever the two extractions could differ in what they return. The simplest correct trigger is "whenever any pair is live". A cheaper trigger, for example only when a round's winner took a pair, belongs to the build, under one constraint: it never skips an utterance whose two extractions return different commands. This matters because pairs also widen which words can start a pattern, which moves coverage, so a difference can arise even where no winner took a pair.
- **The comparison counts intents.** For each intent, the parser counts the commands each extraction returns, after the parser's own gates and bar. The extraction through pairs is kept only when every intent the exact extraction returns appears in it exactly as many times. An intent the exact extraction does not return is free: that is a rescue.
- **Fewer means a lost command** (adr-0013). This is shapes 1 and 2 below.
- **More, of an intent the exact extraction also returns, means said twice** (adr-0014). This is shape 3 below, where debounce would fire the fragment's value instead of the repeat's.
- **Values are not compared.** A command that both extractions return, the same number of times, may carry different slot values. That is the rescue: a pair corrects a value the exact reading read wrong or short, and comparing values would revert it.
- **What is kept is a whole extraction.** Its commands, order, scores, slot values and substitutions are kept as they are; the exact extraction lists no substitutions. Rounds are never spliced from the two.
- **The eager gate.** It must still never name a command the flush would not fire (`Documentation~/scoring.md` §3). A buffer can fall back once later words arrive: "set heading one two to" fires `set heading` through the pair, until "base now" arrives. So the eager gate holds a buffer whose winning reading took a word through a pair, when later words could make the flush keep the exact extraction. The known case is a pair-taken word at the end of the winner's span that, read exactly, can start an active pattern. The build sets the exact condition and errs toward holding. A buffer that already falls back as it stands gets the exact extraction's verdict.
- **Switch off.** Only the exact extraction exists, so the result is the same as today on every input.
- **Debug record.** When the exact extraction is kept, the parse records that it fell back, and the intent whose count differed, so a fallback can be traced in the Command Debug window and the session debug log. The format and any session-log schema bump belong to requirements.
- **The invariant it gives.** With the switch on, every intent the switch-off parse returns is returned exactly as many times. This holds by construction.

## The decisions it puts to whoever drives it

The consumer, or the developer building with VoXR, drives it.

- **No new choice.** It adds no setting and no new choice. It is part of sound-alike matching, so the existing switch turns it off with the rest.
- **The four decisions of the sound-alike design stay the consumer's.** Which near-sound-alike pairs to add, whether to switch off a built-in pair, whether to prune twins, and whether to keep the feature on at all are unchanged.
- **The risk of adding a pair narrows.** An added near-sound-alike pair (for example `one`→`on`) can no longer cost a command that fires exactly in the same utterance, so what that pair risks is reduced to added fires.
- **The cost a consumer accepts.** In an utterance holding both a rescue and a loss, the rescue goes silent, as with the switch off.

Nothing here dominates for a consumer: the fallback trades that rescue for the command it protects.

## Dynamics and failure modes

- **Shape 1, a number slot that ends its pattern, ahead of the next command.** With `set heading {heading}`, heading exactly three words wide, beside `to base now`, heard as "set heading one two to base now": read through the pair, "to" is "two", so the extraction through pairs fires heading = "one two two" and `to base now` does not fire. The exact extraction returns `to base now`, so it is kept: `to base now` fires at 0.6, and `set heading` does not fire, as with the switch off. With heading one to three words wide, counts are equal and nothing changes: both fire, with heading = "one two".
- **Shape 2, an optional literal that ends its pattern, ahead of the next command.** With `go now ?to` beside `two ahead now`, heard as "go two ahead now": `?to` takes "two" and lifts `go now` from 0.33 to 0.6, so through pairs `go now` fires and `two ahead now` does not. The exact extraction is kept, and `two ahead now` fires at 1.0, as with the switch off.
- **Shape 3, said twice.** With `set {b}`, b one or two words wide, beside `switch to weapons`, heard as "set to three set three": through pairs it gives b = "two three" and then b = "three", where the exact extraction gives only b = "three", and per-intent debounce would fire only the first. The exact extraction is kept, and set fires b = "three". Over 120,000 random utterances on the parser rig, 28 had such a fragment come first switched on; in none of them did a command that fired switched off stop firing.
- **A rescue lost in a mixed utterance.** This is the rule's cost, because the fallback is whole-utterance. #219's "range to track one to four four" said in the same utterance as shape 1's words falls back whole, so the range rescue is silent, as switched off. It is never worse than off. How often it happens is not yet measured; requirements measures it on the parser rig's fuzz.
- **A fragment of a different intent ahead of a later command.** It stays: this is shape 3's other form. It adds an intent the exact extraction lacks, and nothing tells it from a rescue. It can no longer stop a command that fires switched off, since that would be a lost intent.
- **Commands an eager commit already fired, or an earlier result fired.** They are not revisited. The rule spans one parse, as debounce does today.
- **No loop.** Two extractions and one comparison, never iterated.
- **Cost.** Roughly one more switched-off extraction on utterances that trigger it. The reference figures, from the sound-alike landing's A19 (rig `--bench`, Release, µs per utterance), are main 17.2, switch off 19.0, switch on 22.3; Debug 36.2, 45.6, 51.1. The cost of this rule is provisional.
- **Within-pattern shapes untouched.** A sound-alike at the start of a run ("set heading to five" fires heading "two five") and a required homophone literal right before a slot ("close two three clicks") keep the locked design's behaviour. They are not cross-command, and they stay as they are.

## Boundaries

- **Owns:** the choice between the two extractions of one parse; the eager gate's hold for a buffer whose flush could fall back; the record of a fallback.
- **Takes:** sequential extraction as it stands (selection keys, coverage, the bar, the gates), the four readings, the guards and the live set, all unchanged.
- **Hands off:** the kept extraction goes to the recogniser. Its debounce, confirmation, pending path and events are unchanged.
- **Does not change:** the decoder grammar, scoring, the selection keys, the guards, the pairs or the switch.
- **Not decided here, left to requirements and build:** the cheaper trigger, the eager gate's exact hold condition, and the debug record's format and session-log schema.
- **Out of scope:** within-pattern shapes; the sound-alike landing's other two follow-ups (the `set ?for won {d} ?too to` twin-score mix, and the batch test runner ignoring the recogniser's settings); commands fired by an earlier eager commit or result.
- **Rejected, for the record: the boundary guard** (adr-0013).
- **Rejected, for the record: document only** (adr-0013).
- **Rejected, for the record: choosing round by round.** The two extractions need not share round boundaries, and splicing is untested.
- **Rejected, for the record: comparing slot values.** It reverts rescues.

## What it delivers

Shapes 1 and 2 and the said-twice shape fire as they did switched off. The three cross-command bullets leave the KNOWN_LIMITATIONS entry "A sound-alike beside a number slot is read by a fixed rule, not by what was meant", and the two within-pattern bullets stay. The locked promise "where an exact match existed, it still wins" now holds across commands in one utterance, so on by default can no longer cost a command that fires switched off. That is the outcome R4 held the landing for.

## Status and open items

- **Requirements doc next,** after the G1 lock of this design; owner: the human locks, the session writes the requirements.
- **The cheaper trigger:** build, under the stated constraint.
- **The eager gate's hold condition:** build, erring toward holding.
- **The fallback's debug record and the session-log schema:** requirements.
- **How often a fallback drops a rescue,** measured on the parser rig's fuzz: requirements names the proof; owner: build.
- **Product docs, written with the work:** the KNOWN_LIMITATIONS entry above, the command-recognition guide's sound-alike section, the sequential-extraction section of `Documentation~/scoring.md`, and a CHANGELOG `[Unreleased]` entry; the release number is the human's.
- **Forks:** adr-0013 (exact-extraction fallback), adr-0014 (said twice keeps the exact extraction).
