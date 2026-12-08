---
type: system
topic: sound-alike-matching
status: draft
locked: <set at G1: the date and the human's word, quoted>
updated: 2026-12-09
sources:
  - Planning~/features/issue-219-two-as-to/trail.md (the human's "Go for design doc", 2026-12-09)
  - Planning~/features/issue-219-two-as-to/explore.md
  - Planning~/features/issue-219-two-as-to/homophone-survey.md
  - https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/219
  - decisions/adr-0010-built-in-pairs-homophones-only.md
  - decisions/adr-0011-consumer-adds-and-removes-pairs.md
  - decisions/adr-0012-on-by-default-with-switch.md
---

# Sound-alike matching design

VoXR's grammar decoder (VOSK, closed vocabulary) swaps a word for its sound-alike when both are grammar words, and VoXR's matcher compares words exactly; sound-alike matching makes the matcher accept a heard word as the written word it sounds like. The problem has two sides. First, a pattern literal is swapped for a digit — "to" heard as "two", "full" as "four" — and consumers patch it by hand-writing twin patterns: in The Long Burn, 36 of 106 fires of to/two literals arrived as "two" and fired only through a twin, with up to 12 twins at once and a "never prune" rule. Second, a digit inside a number slot is swapped for a non-digit grammar word — "two" heard as "to" (issue #219: "range to track one to four four", silent on 4 of 4 tries), "four" as "full" or "forward", "five" as "fire", "one" as "on" — and no consumer can patch that, because a number slot's words come from the decoder; The Long Burn has 13 such live utterances, about 2-3 % of the digits "two" and "four" said after another digit. Which phrases swap can't be predicted: with twins present for both, "orient to heading" decoded "two" 22 of 24 times and "orient to track" decoded "to" 35 of 35. So the fix belongs in VoXR's matcher, generic, not per phrase. The goal is issue #219 and the general fix the human took to design on 2026-12-09 after the survey ("Go for design doc"; `Planning~/features/issue-219-two-as-to/homophone-survey.md`). The one constraint that shapes the rest: it changes what matches, never what the decoder hears — the grammar sent to the decoder is unchanged.

> **What's decided.** VoXR keeps a table of sound-alike pairs and applies it at match time, to pattern literals and inside number slots; built-in pairs are true homophones only, a consumer adds and removes pairs, and it is on by default with a switch to turn it off; an exact match always beats a sound-alike match at equal standing. A number is provisional unless a source outside the project sets it.

## The model

- **The table.** The table holds directed pairs (written word, heard word), each read as "a written W may be heard as H".
- **Built-in pairs.** The built-in pairs are the true homophones, entered both ways: two↔to, two↔too, to↔too, four↔for, four↔fore, for↔fore, one↔won, eight↔ate (adr-0010).
- **Consumer pairs.** A consumer adds directed pairs and switches off built-in pairs (adr-0011); The Long Burn would add four→full, full→four, four→forward, five→fire and one→on.
- **Why directed.** Pairs are directed because near-sound-alikes are one-way in the evidence and transitivity is unsafe: if "full" joined the four/for group, the literal "for" in "make for the withdraw line" would match a heard "full".
- **Live pairs.** A pair is live only when both its words are in the active grammar, since the decoder can only emit grammar words. The live set is worked out whenever the grammar is built, so a command-set switch rebuilds it, and it is shown to the developer in the debug window and in the grammar validator's report.
- **Literal side.** A required or optional pattern literal W matches the heard token H when H equals W or (W, H) is live.
- **Number-slot side.** Inside a number run, a heard token H counts as digit D when (D, H) is live, under three guards.
- **Guard (a), next to a true digit.** H sits next to a true digit word in the same run, before or after it, so a run is never made of sound-alikes alone and a lone "to" is never a number.
- **Guard (b), the next literal.** H is not taken when the pattern's next element after the slot is a literal that H matches exactly: "set {a} to {b}" heard as "set one to four" still gives a = "one".
- **Guard (c), width.** The slot's max width still caps the run, and sound-alikes count toward its min and max width.
- **Slot start.** A sound-alike may stand first in the run when a true digit follows it, as in 2026-11-02's "minus forward zero" for "minus four zero", which round 1's narrow fix A1 would have missed.
- **Value.** The slot value comes back normalised to digit words ("one two four four"), so the existing digit parser works; the raw text and the per-word list keep what was heard. The slot-value contract, "the number words as spoken", becomes "as spoken, with sound-alikes normalised to their digits", which is a product-doc change.
- **Scoring.** A sound-alike match scores exactly as an exact match does, with the same per-element credit, which is parity with a hand-written twin today.
- **Tie-break.** When two candidates tie on everything the comparator ranks today before calling a tie, the one with fewer sound-alike substitutions wins. This keeps every existing ordering and resolves a kept twin against its original: both now match "orient two heading", and the twin, exact, wins, as it does today.
- **Confidence.** Unchanged: the heard word's confidence counts like any other word's.
- **One predicate everywhere.** Every structural check that compares words uses the same equivalence: the set of words that can start a pattern, the eager gate's prefix and terminal checks, sibling-prefix checks, and whether a slot can start with or extend into a word. A pattern that can start with "to" can therefore also start with "two". The build lists the call sites.
- **Switch off.** With the switch off, matching is exact and gives the same results as today on every input (adr-0012).
- **Redundant twins.** The grammar validator notes a pattern that differs from a sibling pattern of the same command only by a live pair, as information, never as an error, so a consumer can prune its twins.
- **Debug record.** Each substitution is recorded on the attempt in the session debug log (heard word, written word, position), so a wrong match can be traced.

## The decisions it puts to whoever drives it

The consumer, or the developer building with VoXR, drives it.

- **Which near-sound-alike pairs to add for its own grammar and voices.** Adding one rescues that swap but widens what can match: "on"→one would also let "on" stand as a digit next to digits. What is known when choosing comes from the consumer's own session logs, since VoXR's debug log shows each failed attempt.
- **Whether to switch off a built-in pair that misfires in its grammar.** Switching it off gives up that pair's rescues to stop its misfires.
- **Whether to prune its twins once sound-alike matching covers them.** Pruning shrinks the authored surface and removes twin phrases from the decoder grammar, which can itself change what the decoder emits: VoXR emits each literal run as one phrase entry (issue #45), so "orient to heading" then has no competing "orient two heading" phrase. The consumer measures on its own bench first.
- **Whether to keep the feature on at all.** Switching it off returns today's exact matching and today's silent misses.

No option dominates: each added pair trades rescued misses against new chances to match the wrong thing.

## Dynamics and failure modes

- **False accepts.** A sound-alike match can fire wherever a twin could, so the exposure equals today's twins: The Long Burn's "four stop" scores 1.000, and 1244 is spoken "one two four four". The lever stays a command's confirmation requirement, not the score or confidence floors (The Long Burn's recorded rule, `maneuvering/architecture.md:412` in that project). Built-in pairs being homophones only (adr-0010) keeps that exposure from widening for every consumer by default.
- **A literal right after a number slot that is itself a sound-alike** ("{a} to {b}"): stopped by guard (b).
- **A run of sound-alikes alone, or a lone "to" read as a number:** stopped by guard (a).
- **Retired phrasings snapping to live ones through a swap** (The Long Burn's C4 class, e.g. "[unk] two heading two seven zero plus three zero" firing a heading order): not fixed, and not made worse in the observed cases, which already fire through exact matches; the game's own guard remains its answer.
- **Behaviour change on update** (adr-0012): it only adds matches where today nothing or only a twin matched; where an exact match existed, it still wins.
- **"Two" decodes at about 0.5 confidence everywhere** (KNOWN_LIMITATIONS): untouched.

## Boundaries

- **Owns:** match-time word equivalence for pattern literals and number slots; the live-pair set; its reporting.
- **Takes:** the active grammar's word list; the decoder's words and confidences.
- **Does not change:** the grammar sent to the decoder, the decoder, the native bridge, confidence, score weights or thresholds.
- **Out of scope:** enumerated slots, which keep their own values and aliases, already in the consumer's control.
- **Not decided here, left to requirements and build:** the format in which a consumer declares pairs, and the switch's name and place.
- **Not decided here, not aimed at:** C4 retired-phrase snapping, the "two" confidence quirk, and non-digit confusions such as port/report; a consumer may add such pairs, but the design does not aim at them.
- **Rejected, for the record: the narrow slot rescue A1.** A subset of this design; it misses the slot start and the literal side.
- **Rejected, for the record: digit-pair grammar phrases B.** A decoder bias only, on the slot side only, and unmeasurable today.
- **Rejected, for the record: decoder n-best alternatives.** VOSK offers `vosk_recognizer_set_max_alternatives` (`NativeBridge~/include/vosk_api.h:29`) and nothing in VoXR uses it; it is a native-bridge change on the hold-list, unmeasured, and a cost on every decode.
- **Rejected, for the record: docs only.** The status quo; it leaves #219.

## What it delivers

#219's utterances fire with track "one two four four" or "one two zero one" with no consumer change, because to→two is built in. With The Long Burn's added pairs, every one of the 13 live slot failures in the survey would match. Twin patterns become unnecessary (The Long Burn carries them on 6 commands today), and the validator names them. The outcome promised: one fix in VoXR for the whole class instead of per-phrase patches in each game.

## Status and open items

- **Requirements doc next,** after the G1 lock of this design; owner: the human locks, the session writes the requirements.
- **Consumer pair format and switch placement:** requirements.
- **Where the fewer-substitutions key sits among the comparator's keys:** build, constrained by "after every existing key".
- **Proof against The Long Burn's grammar with twins removed:** needs the audio bench to take a consumer grammar (issue #208) or The Long Burn's own copy of the rig; owner: the human and the consumer.
- **Product docs, written with the work:** the slot-value contract, the KNOWN_LIMITATIONS entries `"to" misrecognised as "two"` and `"two" consistently scores low confidence`, and the command-recognition guide.
- **Version:** a behaviour change on by default, additive, so it goes to `[Unreleased]`; the release number is the human's.
- **Forks:** adr-0010 (built-in pairs are homophones only), adr-0011 (the consumer adds and removes pairs), adr-0012 (on by default with a switch).
