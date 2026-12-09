# Landing note: sound-alike-matching

**Why.** VOSK swaps a grammar word for its sound-alike: "two" heard as "to" inside a number, or the literal "to" heard as "two". VoXR matched exactly, so #219's "range to track one to four four" was silent, and consumers wrote twin patterns. The matcher now accepts a heard word as the written word it sounds like. The grammar sent to the decoder does not change.

**What changed.**
- `VoxrSoundAlikeTable` holds the built-in homophone pairs, plus consumer pairs, minus switched-off pairs. A pair is live only when both of its words are grammar words, and the table is rebuilt on every parser build.
- `VoxrCommandRecogniser` gets `soundAlikeMatching` (on by default), `soundAlikePairsAdded`, `builtInSoundAlikePairsSwitchedOff` and `SetSoundAlikeMatching`. The public type `VoxrSoundAlikePair` is new.
- Number runs read a sound-alike as its digit under guards (a), (b) and (c), and values come back as digit words.
- A pattern that took a pair is matched in up to four readings: all pairs, optional literals exact, number runs exact, and exact. The best admitted score wins. On a tie, the reading with fewer substitutions wins, then the order exact, all pairs, optional-exact, run-exact. A fewer-substitutions key sits after every existing comparator key.
- The debug window shows the live set. The construction report lists the live pairs and notes redundant twins. Session-log attempts gain `substitutions`, so `schemaVersion` goes to 5 (ruling R2).
- The rig gets `--sound-alike off`.

**A9 call sites** (all in `VoxrCommandParser.cs`):
- the constructor's start-word widening;
- `MatchReading`, at required and optional literals and the run's `DigitFor`;
- `IsDigitSoundAlike` (the guards);
- `TryMatchNumberSequence` (normalisation);
- `SharedLiteralPrefixLen`, used by `IsCompatiblePrefix` and `BoundaryWordPrefixHazard`;
- `SlotCanExtendWord`;
- `TokensCompatible`;
- `SlotCanStartWithWord`;
- `TwinPairs`.

Left exact on purpose: guard (b)'s compare, enumerated values, true-digit tests, confidence alignment, and the sibling-set frames. The review found no bypass.

**Scope.** Out of scope: The Long Burn's twins and its grammar, enumerated slots, C4 snapping, and the confidence quirk. Ruling R3 keeps survey row "close two fire" unfired (guard (a)). The cross-command shapes are new design work, done as a follow-up. This work lands as it is, per the human's ruling at 11:40Z.

**Trade-offs.**
- The look-ahead guards were dropped for whole-pattern readings, because two look-ahead fixes failed in opposite directions (trail 04:10Z).
- The number-run reading keeps required-literal pairs, so a missed "to" never becomes a digit (06:13Z).
- Slot start is by design: "set heading to five" fires "two five".

**What it could break.** With the switch on by default, commands that used to be silent can fire. A few cross-command shapes also change the outcome (`KNOWN_LIMITATIONS.md`). Inside one pattern, the switch never scores lower than off: 0 such candidates in a 120,000-utterance fuzz.

**How it was proven** (full check and A13 on ec4fd3b):
- **Tests.** The full check is green: host_run gives EditMode 252/252/0/0 and PlayMode 912/912/0/0, the tests-leftovers check is clean, and the samples compile gate and meta_check pass.
- **A11.** The switch-off replay and the prefix verdicts are cmp-equal to main.
- **A12.** No CORPUS row differs, so there are no rows to list: no row holds a pair word.
- **A13.** No b flips, and false fires are 0 for both A and B.
- **A17.** Nothing native moved.
- **A18.** DocCheck verifies 66/66.
- **A19.** Rig `--bench`, µs per utterance at 488 B: Release main 17.2, off 19.0, on 22.3; Debug 36.2, 45.6, 51.1.
- **A20.** The docs were judged.
- **Reviews.** One independent review, plus re-reviews of each blocking fix. The last verdict is ACCEPT.

## Follow-ups
- With `set heading {h}` exactly 3 words wide and a `to base now` command, "set heading one two to base now" reads h = "one two two" and `to base now` stops firing. The human named cross-command design as new work.
- `set ?for won {d} ?too to` heard as "set one one to" scores 0.78 where its twin `set ?for one {d} ?too to` scores 1.0, so pruning that twin loses score (an untried mix of readings).
- `VoxrBatchTestRunner` and the Batch Test window parse with the default sound-alike settings, not the recogniser's declared pairs, so batch and runtime results can differ.
