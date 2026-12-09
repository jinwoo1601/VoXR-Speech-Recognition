# issue-219 — "two" decoded as "to" inside a number slot: explore notes

Round 1, 2026-12-09. Nothing here is locked.

## What the code does today

- **Grammar** (`Runtime/Commands/VoxrCommandParser.cs`, `GenerateGrammarJson`, ~:3251).
  Literal runs are emitted as one phrase entry plus each word. If any slot is a
  NumberSequence slot, the 30 digit words are added **only as single words** (~:3313).
  No phrase entry ever puts two digits next to each other. So in the decoder,
  "one" + "two" and "one" + "to" each cost two single-word transitions, and the
  grammar does nothing to favour "two" after a digit. "to" is in the grammar
  whenever any pattern holds it. In the consumer's grammar it comes from
  `range to track {track}`.
- **Match** (`CountNumberSequenceWords`, ~:3961). This is a greedy walk over
  `VoxrNumberParser.DigitVocabulary` with no backtracking, and it stops at the
  first word that isn't a digit. It is shared by `TryMatchNumberSequence` (the
  match), `CanStartPattern` (the start probe, ~:4411) and `TryMatchSlotByName`.
  Other checks also treat a number slot as "digit words only":
  `SlotCanStartWithWord` (~:5352), `SlotCanExtendWord` (~:5245),
  `SlotValueIsWordPrefixOfSlot` (~:5265), and the terminal check, where
  min == max means a fixed width (~:5132).
- **Value contract** (`VoxrCommand.cs:16`, `:113`). A slot's value is "the number
  words as spoken". `VoxrNumberParser.ParseDigitSequence` throws on any word that
  isn't a digit.

## The consumer's case, checked against its assets (read only)

- `Cmd_QueryClosure.asset` has the patterns `closure`, `range to track {track}`,
  `range two track {track}`, `range to it` and `range two it`.
- In `Slot_Track.asset`, `track` is a NumberSequence slot with `minWords: 4` and
  `maxWords: 4`, so its width is fixed.
- `range to track one to four four` → the slot sees `one` and then stops at
  `to`. That is 1 word, below the minimum of 4, so the required slot is missed
  and the pattern scores 0.33. This matches the issue.
- Other digit homophones in that grammar: `for` (`make for the withdraw line ...`).
  So "four" → "for" inside a track number is the same class of bug. It isn't
  observed yet, but nothing prevents it. `too`, `won` and `ate` aren't in the
  grammar, so the decoder can't emit them there.

## The corpus can't show this yet

None of the 52 entries in `Tests~/Fixtures/audio/manifest.json` has "two" right
after another digit. The "two" fixtures are all at the start of a slot (`two
seven zero`) or stand alone (`bravo two`). `audio/human/` is empty. The bench
also runs only the demo grammar (issue #208), so the consumer's grammar can't be
benched as-is.

## Directions

**A1 — rescue-only twin in the number slot (parser).** When a number run stops
at a twin word (`to`/`too` → `two`, `for` → `four`) and all of these hold:

- the twin follows a digit inside the run (never at the start of the slot)
- the run so far is still below `minWords`
- a digit word follows, or the twin fills the last required place

then the parser takes the twin as the digit and carries on. The value is
normalised (`one two four four`), so `ParseDigitSequence` works, while `RawText`
keeps `to`.

- *For:* it changes no utterance that matches today. The rule only fires where
  the slot would otherwise miss. That fixes this case, because the slot's width
  is fixed. Unit tests on the four logged transcripts prove it. It doesn't need
  #208.
- *Against:* it doesn't fix a variable-width slot whose minimum is already met
  by the digits before the twin (min 1, max 3: `heading one to five` still
  yields `one`). The value is no longer exactly "as spoken", which is a doc
  change to `VoxrSlotMatch.Value`.

**A2 — twin in the number slot whenever a digit follows,** guarded so that it
doesn't fire when the pattern's next element starts with that twin word
(`set {a} to {b}`).

- *For:* it also fixes variable-width slots.
- *Against:* it changes some matches that succeed today. It reaches into the
  prefix and terminal checks listed above (a literal `to` after a number slot
  becomes something the slot can extend into). It needs a sweep over the
  corpus to show nothing that matches today gets worse.

**B — grammar bias.** Emit the 100 digit-pair phrases (`one two`, ...), or only
the 19 that hold "two". This makes "digit two" one cheaper transition than
"digit" + "to".

- *For:* it fixes the problem at the decoder, so it helps confidence and other
  slots too.
- *Against:* it's only a bias. Phrase entries keep the single words, by design
  (`AddPhrase`). Every extra entry also makes every other path a little more
  expensive. It can only be proven by measurement, and today nothing can
  measure it: there's no fixture for it, and #208 blocks benching the
  consumer's grammar.
- The issue's second idea, a grammar that "keeps the sequence constraint so
  `to` isn't a candidate", isn't possible in a Vosk phrase-list grammar short
  of listing every sequence (10^4 for `track` alone, times each prefix). B is
  the closest thing that is possible.

## Recommendation

Take A1 with `to`/`too`/`for`, done as small work. It's the smallest change
that makes the reported utterances fire, and it can't regress any match that
works today. A2 and B can follow separately: B after #208, once the bench
takes the consumer's grammar and a fixture with "two" mid-number exists.

Open sub-question for A1: should a twin in the **last** place, with no digit
after it (`one two four to`), count? The suggested answer is yes, but only when
it fills the slot's last required place and the pattern's next element doesn't
start with that twin word.
