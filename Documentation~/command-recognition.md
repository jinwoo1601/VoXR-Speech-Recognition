# Command Recognition

This guide explains how the SDK turns raw speech into structured commands. It covers the full parsing pipeline, pattern syntax, slot types, scoring, [sound-alike matching](#sound-alike-matching), and the choice between grammar-constrained and free-speech recognition.

---

## Overview: How an Utterance Becomes a Command

When the user speaks, the audio passes through a multi-stage pipeline before your `OnCommandRecognised` handler fires. Understanding these stages helps you diagnose matching issues and tune the system effectively.

```
Microphone Audio
    |
    v
VOSK Recogniser (speech-to-text)
    |  produces a transcript string + per-word confidence
    v
Utterance Buffer
    |  merges consecutive VOSK results within bufferWindow seconds
    |  (handles mid-command pauses that VOSK splits into separate utterances)
    v
Pending Command Check (only while a command is pending)
    |  the flushed transcript is offered to the pending command FIRST:
    |  cancel, then a disambiguation choice, then confirm, then slot-fill
    |  cancel/choice/confirm answers bypass every stage below; a slot-fill
    |  still parses, and a complete new command wins over the fill
    |  (speech that answers nothing falls through and is parsed normally)
    v
Parser (pattern match + scoring)
    |  tries each command pattern against the transcript
    |  uses sliding start to skip preamble/filler words
    |  accepts a heard word as the written word it sounds like
    |  ("two" for "to"), on literals and inside number slots
    |  extracts slot values, computes normalised score (0.0-1.0)
    v
Sequential Extraction
    |  extracts multiple commands left-to-right from a single utterance
    |  ("cease fire launch missiles target hotel one" -> two commands)
    |
    |  leading-required-miss bar -- applied within extraction, before any
    |  threshold: a round whose winner missed its FIRST required element
    |  consumes its span and yields no command, so a round can produce nothing
    v
Threshold Filter
    |  rejects commands below minScore or minConfidence
    |  confidence of -1 (no data) bypasses the minConfidence check
    |  a candidate that clears every gate and lacks only required slots
    |  offers each of them to its registered slot resolver, if one is
    |  registered -- all of them resolve, or none is applied
    |  rejects commands still missing a required slot, at ANY score --
    |  with allowPartialMatch they enter pending state instead
    v
Debounce
    |  suppresses duplicate intents within commandCooldown seconds
    v
Pending Entry
    |  sibling ties enter pending state when disambiguateSiblingTies is on
    |  commands with requiresConfirmation enter pending state
    v
Events: OnCommandRecognised, OnCommandsRecognised, OnUnrecognisedSpeech
        OnCommandPending, OnCommandConfirmed, OnCommandCancelled
```

Each stage is configurable. The most common tuning points are `bufferWindow` (how long to wait for split speech), `minScore` / `minConfidence` (quality thresholds), and `commandCooldown` (debounce window).

Four terms recur throughout this guide:

- **Flush** -- the moment the utterance buffer hands its merged transcript to the parser: at the end of `bufferWindow` (later while [speech is in progress](#speech-in-progress-a-tail-already-being-spoken)), or early via eager flush or a push-to-talk release.
- **Pending** -- a command held waiting for follow-up speech: missing slots, a confirmation, or a disambiguation answer. See [Pending Commands](#pending-commands).
- **Eager flush** -- the opt-in that fires a complete, unambiguous, unextendable command before the window closes. See [Eager flush](#eager-flush-low-latency-complete-commands).
- **Sibling tie** -- two patterns of *different* intents that differ at exactly one required word, so dropping that word leaves them indistinguishable. See [Authoring hazards](#do-not-separate-two-commands-by-a-single-word).

---

## Patterns and Slots

Commands are defined as token arrays. **Literal tokens** must appear in the speech as written, or as a word that [sounds alike](#sound-alike-matching) ("two" for a written "to"). **Slot tokens** (wrapped in `{}`) match against registered slot values.

```csharp
// Pattern: "launch {weapon} target {target}"
// Matches: "launch missiles target alpha one"
// Extracts: weapon="missiles", target="alpha one"
new VoxrCommandDefinition("launch_weapon",
    new[] { new[] { "launch", "{weapon}", "target", "{target}" } })
```

Multi-word slot values (e.g. `"alpha one"`) are consumed greedily -- the parser tries longer matches first to avoid partial matches.

A command can have multiple alternative patterns, each representing a different way the user might phrase the same intent:

```csharp
new VoxrCommandDefinition("launch_weapon", new[] {
    new[] { "launch", "{?quantity}", "{weapon}", "target", "{target}" },
    new[] { "fire", "{weapon}", "at", "{target}" },
})
```

---

## Optional Slots

Prefix a slot reference with `?` to make it optional. The parser consumes it if present and skips it if absent -- both phrasings match the same intent.

```csharp
// "{?quantity}" is optional
new[] { "launch", "{?quantity}", "{weapon}", "target", "{target}" }
// Matches both: "launch missiles target alpha one"
//           and: "launch two missiles target alpha one"
```

Optional literal tokens also work: `"?the"`, `"?a"`. However, single-character words are unreliable in VOSK grammar mode -- the acoustic model frequently misrecognises or drops them. Prefer slot value aliases instead (see below).

**The `?` for an optional slot goes *inside* the braces: `{?quantity}`.** Writing `?{quantity}` does not make the slot optional -- it parses as a required *literal* token no utterance can ever produce, so every match of that pattern silently misses a required element, with no warning and no exception.

Two pattern shapes carry authoring hazards the parser warns about at construction: a required function word standing between a bare pattern and its slot, and two commands separated by a single word. A third hazard is not a pattern shape at all -- one intent registered by more than one command definition. A fourth shape, a bare pattern whose tail can be read as another command, carries no construction-time warning at all. All are covered in [Authoring hazards](#authoring-hazards), after the scoring and buffering concepts they depend on.

---

## Scored Matching

> This section is the working summary. For the full model — the per-element score table, the selection and tie-break order, the eager-flush verdict rules, and worked examples traced through to their session-log entries — see [Matching and Scoring](scoring.md).

Every match produces a normalised **score** (0.0--1.0) built from two halves: how well the transcript satisfied the pattern, and how much of the utterance the match left unexplained. The parser uses a sliding start to tolerate preamble, hesitations, and false starts, so a pattern can match anywhere in the transcript -- and what it walks past or leaves behind counts against it (see [Coverage](#coverage)).

Two independent thresholds control what gets through, both set on the `VoxrCommandRecogniser` component **in the Inspector**:

```
minScore        0.6    // Reject low-quality pattern matches
minConfidence   0.4    // Reject low VOSK word confidence
```

They are serialized fields with no public setter, so there is no code path for changing them at runtime -- tune them on the component, and regression-test the change with the [Batch Test Runner](api/batch-test-runner.md), which does take both as constructor arguments.

**Score** (`VoxrCommand.Score`) is computed by the parser based on how well the transcript satisfies the pattern, normalised against a *dynamic* denominator. Required tokens always count toward that denominator; optional tokens (`?word` literals and `{?slot}` slots) count only when they are actually spoken. An omitted optional therefore drops out of both sides of the ratio rather than diluting it, so a perfect match scores 1.0 whether or not its optional tokens were uttered — taking advantage of optionality is never penalized. A missed *required* token still pulls the score down, and so does anything the match left unexplained — see [Coverage](#coverage).

**Confidence** (`VoxrCommand.Confidence`) is the minimum per-word VOSK acoustic confidence across matched tokens. This reflects how certain VOSK was about the words it heard. A value of `-1` means no word-level data was available *for the matched span* (usually injected text, which carries none), which bypasses the `minConfidence` check entirely -- the command is accepted or rejected on score alone. See [the two gates](scoring.md#minconfidence-default-04) for the second, less obvious way `-1` arises and for how a repeated word resolves.

### Coverage

The sliding start can begin a match anywhere in the utterance, and a pattern stops when its elements run out. A command is therefore scored on how much of the utterance it **explains**, not only on how neatly it matched the part it chose: `coverageWeight` (default `1.0`, named `skippedWordPenalty` before #65) adds every in-grammar token the match leaves unexplained to the score denominator — both those the start walked past to reach the match and those left over after it.

Without the leading half, any stray sentence whose *tail* happened to resemble a short pattern would execute it at a full 1.0 — "thrusters port", misheard as "thrusters report", would skip the unmatched "thrusters" and fire a one-word `report` command.

| Utterance | Matched pattern | Score |
|-----------|-----------------|-------|
| `disengage` | `["disengage"]` | `1 / 1` = 1.0 |
| `target disengage` | `["disengage"]` | `1 / (1 + 1)` = 0.5 -- rejected at the default `minScore` |
| `disengage target` | `["disengage"]` | `1 / (1 + 1)` = 0.5 -- the trailing side, charged the same |
| `launch launch all missiles target hotel one` | 5-element `launch_weapon` form | `5 / (5 + 1)` = 0.83 -- still accepted |

The charge is proportional, so it only bites patterns short enough to be swallowed whole by a longer utterance; longer commands still absorb a false start.

**It is applied while candidates are compared, not to the winner afterwards.** So it decides *which pattern wins* — and that is what stops a bare pattern out-ranking a slot-filled sibling that explained more of what was said (see [the function-word hazard](#never-leave-a-required-function-word-between-a-bare-pattern-and-its-slot) above).

Three things go uncharged (the third with one exception, noted below):

- **`[unk]` tokens.** Out-of-grammar preamble and hesitation are exactly what the sliding start is for, so filler VOSK could not resolve stays free — and it is transparent rather than a run terminator, so one noise token cannot hide the real leftovers behind it. Only the literal `[unk]` is exempt, which is why `freeSpeechMode`, `InjectText`, and the batch runner charge trailing filler that the grammar-constrained decoder would have hidden.
- **Words before a previous match ended.** Counting restarts after each extracted command, so chained commands in one utterance ("cease fire resume fire") do not penalise each other.
- **Trailing tokens that could begin another match.** Counting stops at the first token some active pattern can be matched from with more of its required elements matched than missed — including a pattern that gets there by missing leading elements the decoder dropped — which is what keeps multi-command utterances intact: "cease fire launch missiles target hotel one" scores `cease_fire` at a full `2 / 2`, not `2 / 7`. The exception is a token the candidate's own next required element just tried and failed to match, which is always charged — see [the full rule](scoring.md#what-counts-as-orphaned).

Set `coverageWeight` to `0` to restore the pre-#31 behaviour — note this also switches off the #42 protection added in #65, so a bare pattern can once more win over its slot-filled sibling. Raise it above `1.0` to demand that a command be an even larger share of what was said.

Existing grammars re-score on upgrade, with no compatibility mode. The visible change is that a short command trailed by words the grammar cannot place may stop firing where it used to — see [Known Limitations](../KNOWN_LIMITATIONS.md) for the measured cases and the authoring responses. The full rule, including the orphan test above and the exception that keeps it from rewarding a worse match, is in [Matching and Scoring](scoring.md#2-coverage).

When tuning thresholds:
- Start with the defaults (`minScore=0.6`, `minConfidence=0.4`) and adjust based on testing.
- Don't push `minConfidence` above `0.5` unless you've verified your vocabulary avoids "two" and other low-confidence words (see [Known Limitations](../KNOWN_LIMITATIONS.md)).
- Use the [Batch Test Runner](editor-testing.md#batch-test-runner) to regression-test threshold changes.

---

## Slot Value Aliases

Map variant words to canonical values so the parser normalises them automatically:

```csharp
var quantity = new VoxrSlotDefinition("quantity",
    new[] { "one", "two", "three", "all" },
    new Dictionary<string, string> { { "a", "one" }, { "jackals", "jackal" } });
```

When VOSK transcribes `"a"`, the alias resolves it to `"one"` in the extracted slot value. Aliases are included in the generated grammar JSON, so VOSK knows to listen for the variant words.

**Validation:** The parser warns at configure time about slot *values* and alias keys alike that are uppercase (VOSK outputs lowercase, so such a form can never match), that carry punctuation (VOSK strips it -- write `oclock`, not `o'clock`), or that are a single character. The last is informational: short tokens are recognised unreliably, but `a` above is deliberate, since an alias to a longer canonical resolves when VOSK does hear the word and costs nothing when it is dropped. Unlike the Editor-only authoring scans in [Authoring hazards](#authoring-hazards), these warnings fire in player builds too.

---

## Dynamic Slot Filtering

Slot value providers let you narrow which values the parser accepts for a slot at runtime, without changing the VOSK grammar. This is useful when the set of valid targets, items, or options changes based on game state -- for example, only allowing the player to target enemies currently on screen, or restricting weapon selection to what's in their inventory.

```csharp
// Register a provider that returns only currently visible targets
commandRecogniser.RegisterSlotValueProvider("target", () =>
{
    return visibleTargets.Select(t => t.voiceName).ToArray();
});

// When targets change (spawn, die, enter/leave view), rebuild the parser
commandRecogniser.NotifySlotChanged();
```

### How it works

The **grammar** (VOSK vocabulary) always contains the full universe of slot values registered via `Configure()`. This means VOSK can transcribe any value at any time. The **parser** is rebuilt with only the provider's active values, so excluded values produce `OnUnrecognisedSpeech` instead of `OnCommandRecognised` -- or, on a command that sets `allowPartialMatch`, `OnCommandPending` asking for the slot to be filled again, since an excluded value reads as an unfilled slot rather than as a wrong one.

This two-layer design avoids the audio gap that grammar rebuilds cause (see [Command Sets](command-sets.md)). The trade-off: VOSK may still transcribe an excluded value since it's in the grammar, but the parser will reject it.

### Alias filtering

Aliases that point to excluded canonical values are automatically pruned. If "hotel one" is excluded, the alias "h one" → "hotel one" is also removed from the parser.

### Null and empty providers

- A provider returning **null** is treated as "no opinion" -- the slot uses its full static values.
- A provider returning an **empty array** means nothing matches -- all values for that slot are excluded.
- `NumberSequence` slots are unaffected by providers.

### When to use dynamic slots vs command sets

| | Dynamic Slot Filtering | Command Sets |
|---|---|---|
| **What it narrows** | Which *values* a slot accepts | Which *commands* are active |
| **Grammar impact** | None -- no audio gap | Full rebuild -- ~50ms audio gap |
| **Best for** | Contextual value lists (targets, items, locations) | Mode switching (weapons, navigation) |
| **Combines with** | Command sets (orthogonal) | Dynamic slots (orthogonal) |

The two features are complementary. Use command sets for coarse mode switching and dynamic slots for fine-grained value filtering within a mode.

---

## NumberSequence Slots

Capture spoken number words for headings, frequencies, grid coordinates, and similar numeric commands:

```csharp
var heading = VoxrSlotDefinition.NumberSequence("heading", minWords: 1, maxWords: 3);

// "heading two seven zero" -> heading="two seven zero"
// "heading one eight"      -> heading="one eight"
```

The parser greedily consumes consecutive number words within the configured `minWords`/`maxWords` range. The accepted set is the full `VoxrNumberParser.DigitVocabulary`, plus a live sound-alike next to a digit ([Sound-alike matching](#sound-alike-matching)) — zero through nineteen, the tens (twenty, thirty, …, ninety), plus `hundred` and `thousand`. The full vocabulary is merged into the grammar JSON automatically, with the ten doubled digits "zero zero" to "nine nine" as phrase entries ([What the grammar contains](#what-the-grammar-contains)).

> **The slot value is the spoken words, not a number.** The value is the number words as spoken, with sound-alikes normalised to their digits. Heard as `one to four four`, a slot returns `"one two four four"` (see [Sound-alike matching](#sound-alike-matching)). `cmd.GetSlot("heading")` returns `"two seven zero"`, never `"270"`. `int.TryParse` on it fails on every utterance and returns `0` — silently, since `TryParse` does not throw — which reads as a command that simply never works. Convert the value yourself with [`VoxrNumberParser`](api/number-parser.md).

### Converting the value

`VoxrNumberParser.ParseDigitSequence()` handles digit-by-digit utterances ("two seven zero" → `270`) and rejects anything outside `zero`–`nine`. `VoxrNumberParser.ParseCardinal()` handles cardinal phrases ("two hundred" → `200`) and accepts the whole vocabulary. Both throw `FormatException` on words they do not accept, rather than returning a sentinel you could branch on, so the canonical pattern is to try the digit path first and fall back to the cardinal one. Guard for the empty string separately: an unmatched slot makes `GetSlot` return `""`, and both parsers map that to `0` rather than throwing — without the guard an absent slot silently becomes heading zero.

```csharp
using System;
using VoXR.Commands;

// Returns false when the slot is absent or the words parse as neither form.
static bool TryParseNumberSlot(VoxrCommand cmd, string slotName, out int value)
{
    value = 0;
    string words = cmd.GetSlot(slotName);   // e.g. "two seven zero" — words, not digits
    if (string.IsNullOrEmpty(words))
        return false;

    try { value = VoxrNumberParser.ParseDigitSequence(words); return true; }
    catch (FormatException) { }             // contains "ten"+ or a cardinal — try the other path

    try { value = VoxrNumberParser.ParseCardinal(words); return true; }
    catch (FormatException) { return false; }
}

commandRecogniser.OnCommandRecognised += cmd =>
{
    if (cmd.Intent == "set_heading" && TryParseNumberSlot(cmd, "heading", out int heading))
        Debug.Log($"Heading: {heading}");
};
```

The order is load-bearing, because the two parsers read the same words differently: `"two seven zero"` is `270` on the digit path but `9` on the cardinal one, so trying the digit path first is what lets digit dictation win. And a phrase only the cardinal path accepts gets its reading whatever the speaker meant — `"two seventy"` throws on the digit path, then parses as `72`, not the `270` most speakers intend by it.

So the fallback resolves *which parser* to use, not what the speaker meant. Pick one convention per slot: where a slot is always dictated digit-by-digit, call `ParseDigitSequence` alone and treat the `FormatException` as a misrecognition.

---

## Sound-alike matching

In grammar mode the decoder can return only grammar words, and when two of them sound alike it sometimes returns the wrong one. "Switch to weapons" can arrive as `switch two weapons`. A track number spoken "one two four four" can arrive as `one to four four` ([#219](https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/219)). A parser that compares words exactly rejects both, and nothing tells the speaker why. Sound-alike matching makes the parser accept a heard word as the written word it sounds like, on pattern literals and inside `NumberSequence` slots. It is on by default.

It changes what matches, never what the decoder hears. The grammar sent to VOSK is the same with the feature on or off, and so are confidence, the score weights and the thresholds.

### The built-in pairs are true homophones

A pair is directed. It names a written word and a word the decoder may return in its place, so the pair `four`→`full` lets a heard "full" stand for a written "four" and says nothing about a written "full".

The built-in table holds the true homophones only, each entered in both directions:

| Words | Built-in pairs |
|-------|----------------|
| two, to, too | `two`↔`to`, `two`↔`too`, `to`↔`too` |
| four, for, fore | `four`↔`for`, `four`↔`fore`, `for`↔`fore` |
| one, won | `one`↔`won` |
| eight, ate | `eight`↔`ate` |

Near sound-alikes such as "full" or "forward" for "four", "fire" for "five", and "on" for "one" are not built in. Which of them a decoder produces depends on the grammar and the speaker, and they cannot be grouped safely. If "full" joined the four/for group, the literal "for" in "make for the withdraw line" would match a heard "full". Add the pairs your own session logs show you need (see [Switch it off, add pairs, or switch off built-in pairs](#switch-it-off-add-pairs-or-switch-off-built-in-pairs)).

### A pair is live only when both its words are in the grammar

The decoder cannot return a word the grammar does not hold, so a pair applies only while both its words are grammar words. The parser works out this live set each time it is built, which happens on `Configure`, `SetActiveSets`, `RebuildParser` and `NotifySlotChanged`. Switching command sets therefore changes which pairs are live.

The words it checks are the active patterns' literals, the slot values and alias keys the parser holds, every number word when the parser holds a `NumberSequence` slot, and the confirm and cancel vocabulary. The built-in `two`↔`to` pairs are live in a grammar with a `NumberSequence` slot, which puts "two" in, and a pattern that uses "to". A pair that is not live has no effect and logs nothing.

### On pattern literals

A required or optional literal matches a heard word when the word is the literal itself, or when a live pair leads from the literal to that word. With the built-in pairs, `["switch", "to", "weapons"]` matches `switch two weapons`, which used to need a hand-written twin pattern `["switch", "two", "weapons"]`.

An optional literal, like a required one, takes a word through a pair whenever the pair matches. Taking it can cost the rest of the pattern a better reading, so the pattern is then also matched other ways and the best reading is kept ([Four readings, and the best one wins](#four-readings-and-the-best-one-wins)). `turn ?to {heading}`, with `heading` three words wide, heard as `turn two seven zero` gives `heading` = `"two seven zero"`, the exact reading, and heard as `turn two two seven zero` gives `"two seven zero"` through the pair, as a twin `turn ?two {heading}` would. Every reading but the exact one keeps the pairs on required literals, so a required literal right before a number slot keeps a word it matches through a pair wherever one of those readings scores higher than the exact one. The exact reading, in which the literal misses and the slot reads the word as a digit, is kept when it scores at least as high: when the slot needs the word, when the rest of the pattern reads better with the word in the slot, and at a tie. `set to {a} {b}`, `a` one to three words and `b` one word, heard as `set two two seven one`, gives `a` = `"two two seven"` and `b` = `"one"` at `0.75`, as with the switch off: with "two" kept for "to", `a` reads `"two seven one"` and `b` is left without a word, at `0.5` ([Known Limitations](../KNOWN_LIMITATIONS.md#a-sound-alike-beside-a-number-slot-is-read-by-a-fixed-rule-not-by-what-was-meant)).

The parser uses the same rule everywhere it compares a pattern word with a heard word or with another pattern's word. That covers the words that can start a pattern, the eager-flush prefix and terminal checks, the sibling-prefix checks, and whether a slot can start on or extend into a word. A pattern that can start with "to" can therefore also start with "two", and the [eager flush](#eager-flush-low-latency-complete-commands) gives `switch two weapons` the verdict it gives `switch to weapons`, except where the eager gate [holds a buffer whose flush could fall back](#across-commands-the-exact-extraction-is-the-fallback).

### Inside number slots, under three guards

Inside a `NumberSequence` run, a heard word that is not a number word counts as a digit when a live pair leads from that digit to the word. Heard as `one to four four`, the run reads "one two four four". Three guards stop ordinary words being read as digits:

- **(a) A true digit stands next to it.** The sound-alike must sit directly before or after a real number word in the same run. A run is never made of sound-alikes alone, so a lone "to" is never a number, and neither is "to to".
- **(b) The literal right after the slot keeps its word.** If the pattern element right after the slot is a literal, required or optional, and the heard word is that literal exactly, the word is left for it. `set {a} to {b}` heard as `set one to four` gives `a` = `"one"` and `b` = `"four"`. The guard looks at that one element only. Past an optional element or another slot, the run may take a word a later element asks for, and the pattern's [exact reading](#four-readings-and-the-best-one-wins), which leaves the word alone, is then kept when it scores at least as high: `set {a} ?please to {b}` and `set {a} {unit} to {b}` heard as `set one to four` also give `a` = `"one"`. Where the run's reading scores higher, it is kept: `set {a} {unit} to {b}` heard as `set one to degrees to four` gives `a` = `"one two"`, `unit` = `"degrees"` and `b` = `"four"`. Nothing after the end of the pattern is looked at, so the guard does not protect the next command's words. Where taking one would cost that command, the parser keeps the [exact extraction](#across-commands-the-exact-extraction-is-the-fallback) instead.
- **(c) The slot's width still holds.** A sound-alike takes one of the slot's `maxWords` places like any digit, and it counts toward `minWords`. A digit supports a sound-alike before it only if the digit also fits inside `maxWords`. Against a slot one to three words wide, `dial one to three four` reads "one two three".

The first word of a run may be a sound-alike when a true digit follows it. With the pair `four`→`forward` added, and "forward" a word of the active grammar, `heading one three five minus forward zero` against `heading {heading} minus {mark}` gives `mark` = `"four zero"`.

Enumerated slots are not covered. Their values and aliases are already yours to declare, so add an alias for a word the decoder swaps in.

### Four readings, and the best one wins

The parser matches a pattern in one pass from left to right, so a word it takes through a pair at one element can cost the rest of the pattern a better reading. When a pattern took any word through a pair, the parser also matches it exactly, with no pairs, as it does with the switch off. When an optional literal took one of those words, the parser also matches the pattern with optional literals exact and the pairs on required literals and in number runs kept. When a number run read a sound-alike as its digit, the parser also matches the pattern with number runs exact and the pairs on literals kept. It keeps the reading with the highest score among those that are candidates at all, that is, that have no more required elements missed than matched ([admission](scoring.md#admission-what-counts-as-a-candidate-at-all)). An equal score goes to the reading that took fewer pairs, so the exact reading wins every tie it is in. Two readings equal on both go to the reading with every pair first, then to the one with optional literals exact, then to the one with number runs exact. So no pattern scores lower with the feature on than with it off, and a pattern that took no pair is matched once.

| Pattern | Heard | Through every pair | Optional literals exact | Number runs exact | Exactly | Kept |
|---------|-------|--------------------|-------------------------|-------------------|---------|------|
| `turn ?to {heading}`, `heading` three words | `turn two seven zero` | `0.11`, "two" taken for "to", `heading` short | `1.0`, `heading` = `"two seven zero"` | not matched | `1.0`, the same | exact (tie) |
| `turn ?to {heading}`, `heading` three words | `turn two two seven zero` | `1.0`, `heading` = `"two seven zero"` | `0.67`, `heading` = `"two two seven"` | not matched | `0.67`, the same | through every pair |
| `turn ?to {heading}`, `heading` three words | `turn two seven to` | `0.11`, "two" taken for "to", `heading` short | `1.0`, `heading` = `"two seven two"` | not matched | not a candidate, `heading` short | optional literals exact |
| `close ?to {range} clicks`, `range` one or two words | `close two three clicks` | `1.0`, `range` = `"three"` | `1.0`, `range` = `"two three"` | not matched | `1.0`, the same | exact (tie) |
| `go ?to {d} now`, `d` one to three words | `go two one to now` | `1.0`, "two" taken for "to", `d` = `"one two"` | `1.0`, `d` = `"two one two"` | `0.45`, `d` = `"one"`, "now" missed | `0.4`, `d` = `"two one"`, "now" missed | optional literals exact (tie, one pair against two) |
| `go to {a} ?please to {b}`, `a` and `b` one to three words | `go two one to four` | `0.4`, `a` = `"one two four"`, "to" and `b` missed | not matched | `1.0`, `a` = `"one"`, `b` = `"four"` | `0.8`, `a` = `"two one"`, "to" missed | number runs exact |

A reading marked not matched is the same as the reading through every pair, because nothing it declines took a pair there, so the parser does not match it again.

The third row is a heading of two seven two with its last "two" returned as "to", the issue #219 swap. Through every pair, the optional "to" takes the first "two" and the heading is left two words long; exactly, the last "to" is not a digit. Only the reading with the optional literal exact fills the heading. In the fifth row the two readings through pairs tie, and the one with the optional literal exact, which takes one pair where the other takes two, is kept. In the last row, through every pair the required "to" takes "two", and run `a` then reads the later "to" as a digit, because guard (b) looks only at `?please`, the element right after the slot. Exactly, "to" misses "two" and `a` reads `"two one"`. Only the reading with number runs exact keeps both: it reads the command as the twin `go two {a} ?please to {b}` does. An optional slot in place of `?please`, as in `go to {a} {?unit} to {b}`, reads the same way.

The kept reading is the one reported everywhere: its score, its slot values, and its substitutions in the [debug record](#see-what-it-did), where an exact reading lists none.

The four readings are the pattern with every pair it can take, with none, with every pair except those on optional literals, and with every pair except those in number runs. No reading declines a pair on a required literal while it keeps the pairs in number runs. A required literal that declined its pair would miss, and its heard word could then join the number run after it: `close to {range}`, `range` one or two words, heard as `close two to` would give `range` = `"two two"`. Since no reading does that, the exact reading's `range` = `"two"` at `0.5` is kept, as with the switch off. Three more mixes are never tried:

- **Pairs on required literals, with optional literals and number runs both exact.** `set ?for won {d} ?too to`, `d` one or two words, heard as `set one one to`, needs "won" to take "one", `d` to stop at "one", and `?too` to leave "to" for the last literal. It gives `d` = `"one"` at `0.78`, the reading with number runs exact, in which `?too` takes "to". Its twin `set ?for one {d} ?too to` scores `1.0` (see [Scoring and the tie-break](#scoring-and-the-tie-break)).
- **Pairs on optional literals, with required literals and number runs both exact.** `set ?for to {a} {b}`, `a` one to three words and `b` one, heard as `set four two two seven one`, gives `a` = `"four two two"`, `b` = `"seven"` at `0.60`, as with the switch off. Its twin `set ?four to {a} {b}` scores `0.78` with `a` = `"two two seven"`, `b` = `"one"`.
- **A pair at one optional literal and none at another.**
- **Pairs in one number run and none in another.** `set {a} ?please to {b}`, `a` and `b` one to three words, heard as `set one to four to` gives `b` = `"four"` at `0.8`, as with the switch off. Through every pair, run `a` takes the first "to" and reads `"one two four"`. Reading the last "to" as `b`'s second digit would need run `a` exact and run `b` through its pair.

### The value comes back as digit words

A number slot returns each sound-alike written as the digit it stood for, so [`VoxrNumberParser`](api/number-parser.md) reads the value unchanged. The slot value is the number words as spoken, with sound-alikes normalised to their digits. Heard as `range to track one to four four`, `GetSlot("track")` returns `"one two four four"`. `RawText` keeps what the decoder returned, and so do the per-word `VoxrWord` entries and their confidences.

### Scoring and the tie-break

A sound-alike match scores exactly what an exact match scores, with the same credit per element. That is also what a hand-written twin pattern scores for the same reading. The two patterns can still keep different readings, because the twin takes its word exactly in every reading, so removing a twin can move a score. `set ?for won {d} ?too to`, `d` one or two words, heard as `set one one to`, scores `0.78` with `d` = `"one"`, where its twin `set ?for one {d} ?too to` scores `1.0`. The twin's exact reading matches "one" for its literal and takes no pair. For the original that is a pair on "won" and none anywhere else, a mix none of the four readings tries. The heard word's confidence counts like any other word's.

When two candidates tie on every key [selection](scoring.md#3-selection-which-candidate-wins) ranks, the one with fewer sound-alike substitutions wins, ahead of registration order. The key sits after every other key, so it changes no ordering that existed before and only settles what would otherwise fall to registration order. With the twin `["switch", "two", "weapons"]` kept beside `["switch", "to", "weapons"]`, both match `switch two weapons`, and the twin wins because it matches exactly. The same holds across intents. Of two commands that differ only by a sound-alike, the one the heard word matches exactly wins.

### Across commands, the exact extraction is the fallback

The four readings settle one pattern. Across commands in one utterance, a pattern's reading through a pair can take a word another command needed. With `set heading {heading}`, `heading` exactly three words wide, beside `to base now`, a heard `set heading one two to base now` read through the pair fills the heading as `"one two two"` with the "to", and `to base now`, left without its first word, does not fire. With the switch off, `to base now` fires. So the parser also reads the whole utterance exactly.

When the utterance holds a word that is the heard word of a live pair, the parser extracts it twice: through the pairs, as described above, and exactly, which is what the switch off returns. An utterance with no such word is extracted once, since the two extractions would be the same. For each intent, the parser counts the commands each extraction returns that score at or above `minScore`, after [admission](scoring.md#admission-what-counts-as-a-candidate-at-all) and the [leading-required-miss bar](scoring.md#the-leading-required-miss-bar). If any intent the exact extraction returns appears a different number of times in the extraction through pairs, the parser keeps the exact extraction, whole: its commands, their order, scores and slot values, with no substitutions listed. Otherwise the extraction through pairs stands. Rounds are never spliced from the two.

- **Fewer of an intent through pairs is a lost command.** That is the case above. An optional literal that ends its pattern does the same: with `go now ?to` beside `two ahead now`, a heard `go two ahead now` read through the pair gives `?to` the "two", which lifts `go now` from `0.33` to `0.6` and leaves `two ahead now` without its first word. The exact extraction is kept, and `two ahead now` fires at `1.0`.
- **More of an intent the exact extraction also returns is a command said twice.** With `set {b}`, `b` one or two words wide, beside `switch to weapons`, a heard `set to three set three` gives `set` twice through the pairs, with `b` = `"two three"` and then `"three"`, where the exact extraction gives it once, with `"three"`. Per-intent [debounce](#debounce) would fire the first, the fragment's value. The exact extraction is kept, and `set` fires once, with `b` = `"three"`.
- **An intent the exact extraction does not return is free.** That is a rescue, and it stays: `range to track one to four four` still fires with `track` = `"one two four four"`.
- **Slot values are not compared.** Where both extractions return an intent equally often, the values read through the pairs stay, so a pair that corrects a value is kept.

Where the counts agree, nothing changes. With `heading` one to three words wide, `set heading one two to base now` fires both commands, with `heading` = `"one two"`, and `wait ?for` beside `four stop`, heard as `wait four stop`, fires both.

**The invariant.** With the switch on, every intent the switch-off parse returns at or above `minScore` is returned exactly as many times at or above `minScore`. Switching sound-alike matching on can no longer cost such a command; what it can still do is add a command or change a value. The count is taken at `minScore`, not over every command returned, because a fragment the exact extraction returns below the gate never fires, and counting it would force a fallback and cost a rescue for nothing. The `minScore` compared is the one the parser was built with, so a change made in the Inspector during Play Mode reaches the comparison at the next parser build. `minConfidence` is not part of the comparison. With the switch off there is one extraction, and the result is unchanged on every input.

**What it costs.** The fallback keeps a whole extraction, so in an utterance that holds both a rescue and a loss, the rescue goes silent, as it would with the switch off. With `track` exactly four words wide, `range to track one to four four set heading one two to base now` fires `to base now`, and `range to track` does not. That is never worse than switching off. And a fragment matched through a pair, of an intent the exact extraction does not return, still comes ahead of a later command: nothing in the count tells it from a rescue. It can no longer cost that later command where the switch-off parse returns it at or above `minScore`. Both are in [Known Limitations](../KNOWN_LIMITATIONS.md#a-sound-alike-beside-a-number-slot-is-read-by-a-fixed-rule-not-by-what-was-meant).

**The eager flush follows it.** The [eager flush](#eager-flush-low-latency-complete-commands) must never commit a command the flush would not fire. A buffer that already falls back as it stands gets the verdict the switch-off parser gives it. Where the verdict would be `Commit` and the winner took a pair, the buffer is not committed early when a heard word of a live pair inside the winner's span could, read exactly, begin a pattern however many words follow. It gets `None` and waits the full `bufferWindow` for the words that could make the flush fall back. A `HoldExtendable` verdict is left as it is. With the grammar above, the buffer `set heading one two to` is not committed, and when `base now` arrives, `to base now` fires and `set heading` does not. A command an eager commit or an earlier result already fired is not revisited. The verdicts are in [Matching and Scoring §6](scoring.md#6-eager-flush-verdicts).

The fallback has no setting of its own. The `soundAlikeMatching` switch turns it off with the rest of sound-alike matching.

### Switch it off, add pairs, or switch off built-in pairs

Three `VoxrCommandRecogniser` Inspector fields, under **Sound-Alike Matching**, control the feature. [`SetSoundAlikeMatching`](api/command-recogniser.md#methods) sets the same three from code.

| Field | Default | What it does |
|-------|---------|--------------|
| `soundAlikeMatching` | `true` | The switch. Off gives exact matching, which returns what the parser returned before this feature, on every input. |
| `soundAlikePairsAdded` | empty | Pairs added to the built-in ones. |
| `builtInSoundAlikePairsSwitchedOff` | empty | Built-in pairs that stop applying, each in the one direction the entry gives. |

Each list entry is a [`VoxrSoundAlikePair`](api/data-types.md#voxrsoundalikepair). Its **Written** word is the word as a pattern writes it, or the digit a number slot reads. Its **Heard** word is the word the decoder may return in its place. One entry is one direction, so to let "full" and "four" stand for each other, add both `four`→`full` and `full`→`four`.

```csharp
using VoXR.Commands;

recogniser.SetSoundAlikeMatching(
    enabled: true,
    pairsAdded: new[]
    {
        new VoxrSoundAlikePair("four", "full"),
        new VoxrSoundAlikePair("five", "fire"),
    },
    builtInPairsSwitchedOff: new[] { new VoxrSoundAlikePair("to", "two") });

recogniser.SetActiveSets("navigation");   // the parser build that applies them
```

A change takes effect at the next parser build: `Configure`, `SetActiveSets`, `RebuildParser` or `NotifySlotChanged`. The method copies the arrays you pass. Switching off `to`→`two`, as above, stops a written "to" matching a heard "two" and keeps `two`→`to`, so `one to four four` still reads as "one two four four".

An added pair is live only while both its words are grammar words, as a built-in pair is. If two live pairs would let one heard word stand for two different digits, the first one wins. Built-in pairs come first, then added pairs in list order.

**A bad entry is reported, not thrown.** At each parser build, the parser logs a warning naming the list, the entry's index and the problem, and ignores that entry. It does this for an empty or whitespace word, a word holding a space, an uppercase word (the decoder returns lowercase, so it would never match), both words the same, and a switched-off pair that is not built in. The warnings come from the parser build, not from `SetSoundAlikeMatching`. They fire in player builds too, and with the switch off nothing is checked.

### See what it did

- **The [Command Debug window](editor-testing.md#right-panel-command-matching)** shows a `Sound-alikes:` line under the active command sets. It reads `off`, `on, no pair live in the active grammar`, or the live pairs as `written→heard`. It reads the parser in use, so it shows what matches now rather than what the fields will build next. An attempt in the last-match breakdown that took a sound-alike lists each one, as in `heard "to" as "two" at word 4`. When the parse [kept the exact extraction](#across-commands-the-exact-extraction-is-the-fallback), the breakdown shows `Sound-alike fallback: kept the exact extraction` above the attempts, then one line per intent whose count differed, as `<intent>: N through pairs, M exact`, and the attempts are the exact extraction's.
- **The construction-time report** logs the live pairs once per parser build. It also logs each pattern that differs from another pattern of the same command only by live pairs, which is a hand-written twin the table now covers. Both are information, never warnings, and both are Editor-only. With no pair live, the report says nothing about sound-alikes.
- **The [session debug log](editor-testing.md#what-is-recorded)** records each substitution on its attempt in `substitutions`, with the `heard` word, the `written` word it matched as, and its `position` in the whitespace-split `inputText`. Each entry also carries `soundAlikeFallback`, an array of `{intent, countThroughPairs, countExact}` that is empty unless the parse fell back. A `countExact` of `0` is a rescue the fallback dropped, and the entry's attempts are the kept extraction's.

The [batch test runner](editor-testing.md#batch-test-runner) does not read the recogniser's three fields. It always matches with the built-in pairs and the switch on (see [Known Limitations](../KNOWN_LIMITATIONS.md#the-batch-test-runner-matches-with-the-built-in-sound-alike-pairs-not-the-recognisers-settings)).

### The decisions it leaves to you

No setting is right for every grammar. Each pair you add rescues one swap and opens new chances to match the wrong thing, so four decisions are yours:

- **Which near sound-alike pairs to add for your grammar and your speakers.** Each one rescues that swap and widens what can match. `one`→`on` also lets "on" stand as a digit next to digits. Since the [exact extraction is the fallback](#across-commands-the-exact-extraction-is-the-fallback), a pair can no longer cost a command the switch-off parse returns at or above `minScore`, so what it risks is the fires and readings it adds. Choose from your own session logs, where each failed attempt shows what the decoder returned.
- **Whether to switch off a built-in pair that misfires in your grammar.** You give up that pair's rescues to stop its misfires, in the one direction you switch off.
- **Whether to prune twin patterns the table now covers.** The construction-time report names them. Pruning a twin also takes its phrase out of the decoder's grammar, because each run of required literals is one [grammar entry](#what-the-grammar-contains), and that can change what the decoder returns. `switch to weapons` then has no competing `switch two weapons` phrase. And a pattern can read some utterances worse than its twin ([Scoring and the tie-break](#scoring-and-the-tie-break)). Measure on your own bench before and after you prune.
- **Whether to keep the feature on.** Switching it off returns exact matching, and with it the silent misses.

Sound-alike matching does not stop the decoder mishearing. It changes only how the parser reads what was heard. "Two" still decodes at about 0.5 confidence ([Known Limitations](../KNOWN_LIMITATIONS.md#two-consistently-scores-low-confidence)). A phrasing you retired from the grammar can still decode, through a swap, into a live command, as it could before. Words that are neither digits nor homophones, such as "port" and "report", stay unmatched unless you add a pair. And next to a number slot, a to/two word is read by fixed rules rather than by what the speaker meant ([Known Limitations](../KNOWN_LIMITATIONS.md#a-sound-alike-beside-a-number-slot-is-read-by-a-fixed-rule-not-by-what-was-meant)).

---

## Utterance Buffer

VOSK's voice activity detector can split mid-command pauses into separate utterances. The utterance buffer merges consecutive VOSK results within `bufferWindow` seconds before parsing.

`bufferWindow` is an Inspector field on `VoxrCommandRecogniser` -- like the thresholds, it is a serialized field with no public setter, so tune it on the component. Set it to `2.0` for Quest 3. Setting it to `0` disables buffering entirely: each VOSK result is parsed the moment it arrives, and eager flush and prefix hold below no longer apply.

If the speaker says "launch missiles" *pause* "target hotel one" and both results arrive within the window, they are concatenated and parsed as a single command.

**Tuning:** The default is 0.5s (tuned for typical PC latency). Quest 3 VOSK latency adds ~0.5--1.0s to inter-result gaps, so the default is usually too short on device — 2.0s is more reliable. Don't exceed ~2.5--3.0s or unrelated utterances may merge ("cross-command bleed").

### Speech in progress (a tail already being spoken)

The window runs from the buffer's last *final* result, but VOSK finalises a phrase well after the speaker starts it. So the buffer also listens to partial results. While it holds at least one final, a non-empty partial that arrives after the last final marks **speech in progress**, and the buffer does not flush on its timer: neither the full `bufferWindow` nor the [prefix hold](#prefix-hold-shortening-the-ambiguous-wait).

- **The next final ends it**, empty or not. A non-empty final joins the buffer and is judged as usual: eager commit, prefix hold, or window. An empty final lets the buffer flush as soon as its timer allows.
- **It is bounded.** If no final follows, speech in progress ends `bufferWindow` after the last non-empty partial, and the buffer flushes then. The buffer always flushes in bounded time.
- **Empty partials change nothing.** VOSK reports silence as empty partials; they neither start nor extend the wait. A partial while the buffer is empty starts nothing. A partial VOSK reports as `[unk]` (noise, or sound outside the grammar) is not empty, so it does count as speech.
- **It applies to every buffered path**: the plain window, the eager prefix hold, and the timer path while a command is pending.
- **Explicit flushes are unchanged.** `FlushPendingBuffer()` (push-to-talk release) and disabling the component flush at once, speech in progress or not. With `bufferWindow` at `0` there is no buffer and partials are ignored.

It is fixed behaviour, with no Inspector toggle, and it holds in the Editor and in player builds alike. The cost is that speech starting inside the hold or window now joins the buffered command, wanted or not. See [Known Limitations](../KNOWN_LIMITATIONS.md#speech-that-starts-inside-the-hold-or-window-joins-the-buffered-command) ([#207](https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/207)).

### Eager flush (low-latency complete commands)

By default the buffer is driven by its timer alone, apart from [speech in progress](#speech-in-progress-a-tail-already-being-spoken): every command -- complete or not -- waits the full `bufferWindow` before firing. Enable **Eager Flush On Complete Match** in the Inspector to fire a command the instant the buffered speech forms a complete match that *cannot* be extended or completed by more words:

- **Complete and unambiguous** -> fires immediately, with zero buffer latency.
- **A prefix of a longer command**, or a **trailing slot that could still grow** (a multi-word enumerated value such as `"red"` -> `"red dragon"`, or a variable-length number sequence) -> keeps waiting the full window, so split commands are still recovered. "Prefix" is judged against slot vocabularies, not just pattern shape: a lone `{burn_level}` is *not* a prefix of `decelerate {burn_level}`, because no value of the slot begins with "decelerate".
- **Missing a required slot** (the pattern's literals are all in, but an argument has not been spoken yet) -> keeps waiting the full window, even where the arithmetic leaves the partial match above `minScore` -- including a slot a registered [slot resolver](#slot-resolvers-when-the-game-knows-what-the-speaker-left-out) could fill, which costs no score at all. Unlike the case above it never qualifies for the shortened `prefixHoldSeconds` hold, because it is not a complete match. An unspoken slot consumes no words, so such a buffer otherwise looks complete right up to the moment the missing words arrive.
- **Still owing its last word** (the pattern's final required element has not been spoken yet, as in "switch to" against `switch to weapons`) -> keeps waiting the full window. A missing word consumes nothing, so such a buffer looks complete by every other measure; where a sibling command shares the prefix, committing would fire whichever of them happens to be registered first.
- **Missing its own first required element** -> keeps waiting the full window. The eager gate refuses a winner whose first required element matched nothing, above the point where the shortened `prefixHoldSeconds` hold would be armed, so such a buffer never qualifies for it. See [the bar](scoring.md#the-leading-required-miss-bar).
- **Ambiguous between two intents** -> keeps waiting the full window. Where the buffer fits two patterns of *different* intents exactly equally — same score, same span, same literal count — and they differ at just one required word, the winner would be decided by registration order alone. The gate declines rather than commit a coin flip early. This covers the *medial* drop the tail rule above cannot see: `set {ship} mode on` against `set {ship} level on`, heard as "set alpha on". The same command still fires at the end of the window — or, with `disambiguateSiblingTies` on, the speaker is asked which they meant. See [the one-word hazard](#do-not-separate-two-commands-by-a-single-word).
- **Split command** -> fires as soon as its second half completes, instead of waiting another full window on top.
- **Out-of-grammar preamble** (a station address such as "Helm, ...", reported by VOSK as `[unk]`) is skipped, so an addressed command commits as fast as the bare one. Only a *leading* run is skipped: anything left over at the end -- recognised or `[unk]` -- is treated as an in-progress tail and keeps waiting, as does a leading word VOSK did resolve.
- **While a command is pending, the eager path is skipped entirely.** Confirmations, slot-fills, and disambiguation answers always wait the full `bufferWindow` -- `prefixHoldSeconds` does not shorten them either. Push-to-talk's release flush is the way to give follow-up speech a deterministic endpoint.

The feature is off by default; leaving it off keeps the timer-only behaviour above. Each command's eligibility is computed once when commands are configured, so the per-utterance cost is one speculative parse of the buffer per VOSK result, not per command.

**Grammars past the analysis limit.** Deciding eligibility means expanding a pattern's optional elements, which is exponential (2^optionals), so a pattern carrying more than 12 of them is refused rather than partially analysed -- and since a partially analysed set could commit the wrong command, the refusal covers the whole command set. Nothing in it then commits early; every complete match is *held* instead, so it waits `prefixHoldSeconds` where that is set and the full `bufferWindow` where it is not. The parser names the offending pattern, its intent, and its optional count in a warning at construction, so the condition surfaces when the grammar is authored rather than mid-session.

### Prefix hold (shortening the ambiguous wait)

The second bullet above -- a complete command that more speech could still extend -- has to wait, but it does not have to wait the *whole* window. It is only waiting on a continuation, and a speaker who is continuing starts almost immediately; the rest of `bufferWindow` is dead air. `prefixHoldSeconds` gives that state its own, shorter timer:

Set the three fields together in the Inspector (all serialized, none settable from code):

```
Buffer Window                    2.0    // Quest 3
Eager Flush On Complete Match    [x]
Prefix Hold Seconds              0.6    // held matches wait 0.6s, not 2.0s
```

With `["fire"]` and `["fire", "at", "{target}"]` registered, "fire" alone now fires ~0.6s after its final result arrives instead of ~2.0s, provided nothing more is said. If the speaker goes on to say "at hotel one", the partial results for it are [speech in progress](#speech-in-progress-a-tail-already-being-spoken): the buffer waits for that speech's final, at most `bufferWindow` after its last partial, and "fire at hotel one" parses as the longer command. A final later than that comes too late: "fire" has already fired alone.

- Applies **only** to a buffer that already parses as one complete, confident command spanning the whole buffer (bar a leading `[unk]` run). Partial speech mid-split-command and speech that matches nothing keep the full `bufferWindow` — and so does a buffer whose winner was [barred](scoring.md#the-leading-required-miss-bar) for missing its first required element, which the eager gate refuses before it can arm the shortened hold. The barred candidate never fires on either path; what happens at the end of the window depends on the rest of the utterance, which may still yield a command from a later round.
- A grammar too complex for the eligibility precompute to analyse (above) never commits early, but its complete matches are held like any other, so the hold applies to them too.
- **Never lengthens** the wait: a value above `bufferWindow` is ignored.
- **Speech in progress overrides it.** A held match followed by speech waits for that speech's final, past `prefixHoldSeconds`; the wait is bounded by `bufferWindow` after the last partial.
- Re-evaluated on every final VOSK result, so a continuation that does arrive puts the buffer back on the full window for the rest of the utterance.
- Requires `eagerFlushOnCompleteMatch`. Default `0` keeps the full window, i.e. the pre-`prefixHoldSeconds` behaviour.

Tune it against the silence you expect *inside* a command before the continuation's first word is heard, not between commands. Once VOSK reports a partial for the continuation the hold no longer decides. Too short and a slow continuation's first partial arrives after the head has fired; too long and you are back to paying the full window.

> With `prefixHoldSeconds` left at `0`, a command that is *also* a prefix of a longer one is the one case eager flush can't accelerate -- see [Known Limitations](../KNOWN_LIMITATIONS.md). Push-to-talk (`VoxrPushToTalkController.ReleaseTalk` -> `FlushPendingBuffer()`) gives those a deterministic, zero-latency endpoint.

---

## Sequential Extraction

Multiple commands in a single utterance are extracted left-to-right:

```
"cease fire launch missiles target hotel one"
  -> cease_fire + launch_weapon(weapon=missiles, target=hotel one)
```

Both `OnCommandRecognised` (fired once per command) and `OnCommandsRecognised` (fired once with the full batch array) events fire.

`OnCommandsRecognised` is not exclusive to multi-command utterances: a command resolved through the pending path (confirmed, disambiguated, or slot-filled) also arrives in it, as a one-element batch, after `OnCommandConfirmed` and `OnCommandRecognised`. A handler subscribed to both events must expect every command to appear in both.

---

## Debounce

Per-intent debounce suppresses duplicate firings within `commandCooldown` seconds (an Inspector field, default `0.3`). This applies both across separate VOSK results and within a single parse batch from sequential extraction.

If the user says the same command twice quickly (or VOSK produces overlapping results), the second firing is suppressed.

---

## Authoring hazards

The parser scans the grammar at construction for shapes that silently misbehave -- two that go wrong when the recogniser drops a word, and one that is wrong in the registration list itself -- and warns about each in the Editor. A third drop-a-word shape below — a bare pattern whose tail can be read as another command — is **not** machine-detected: nothing warns about it at construction. All are worth designing away rather than discovering in the field.

### Never leave a required function word between a bare pattern and its slot

If a command has a bare pattern *and* a longer one that extends it with a required literal followed by a slot, mark that literal optional:

```csharp
// Warned about -- a dropped "by" leaves the slot-filled form barely above the gate
new VoxrCommandDefinition("decelerate", new[] {
    new[] { "decelerate" },
    new[] { "decelerate", "by", "{burn_level}" },
})

// Safe -- the same two phrasings, with the droppable word optional
new VoxrCommandDefinition("decelerate", new[] {
    new[] { "decelerate" },
    new[] { "decelerate", "?by", "{burn_level}" },
})
```

Short unstressed function words (`by`, `at`, `to`, `mark`) are the tokens VOSK drops most, and speakers elide them too. When one goes missing, the slot-filled pattern loses that element's credit while still counting it in its denominator, so it falls to `2/3` = 0.67 while the bare pattern still matches everything it claims.

**Until #65 that decided it.** The bare pattern scored a flat 1.0, won selection, and the slot value the speaker *did* say was discarded with nothing to signal it -- "decelerate hard burn" executed a default-level decelerate. No threshold tuning reached it, since nothing normalised to 1.0 can be out-scored. [Coverage](#coverage) closes the common case: the bare pattern is now charged for the "hard burn" it leaves unexplained, scores `1/(1+2)` = 0.33, and loses to the 0.67. The command fires **with** its argument.

**The warning stands, and the swap is still worth making** -- what changed is the cost of ignoring it, not the advice. Three reasons: `0.67` clears the default `minScore` by only `0.07`, so anything else going wrong in the same utterance puts it back under the gate; setting `coverageWeight` to `0` brings the old selection behaviour back; and coverage does **not** reach the case where the stranded value's own first word begins some other pattern, because the orphan run terminates there and the bare form is charged nothing -- register `["hard", "stop"]` here and the bug returns in full at the default weight. With the literal optional, an omitted optional drops out of both sides of the ratio, so the slot-filled pattern scores 1.0 whether or not the word was spoken and wins outright -- in the residual case too. Both phrasings then extract the slot, and a bare "decelerate" still matches the bare pattern.

**The swap is not free.** Two costs, both worth knowing before you apply it wholesale:

- **It lowers the score of imperfect matches.** A matched *required* literal adds 1.0 to both sides of the ratio; a matched *optional* literal adds only 0.5 to both. Those are equivalent only when everything else in the pattern matches. As soon as something else misses, `(r - 0.5) / (d - 0.5)` is strictly below `r / d` -- so a partial match that used to clear `minScore` can fall under it. Usually an improvement (a half-heard command stops firing with slots missing), but it is a behaviour change, not a no-op.
- **It stops anchoring what follows it.** A required literal is a word that *must be spoken* before the next element can consume anything. Make it optional and the following slot can claim adjacent tokens the literal never introduced. With `orient heading {heading} ?mark {?elevation}`, a spurious digit after a full three-word heading -- "orient heading two seven zero **four**" -- is now absorbed as `elevation = "four"` and wins on span, where the required form scored `4/5` = 0.8, lost, and dropped the stray digit. Be wary when the slot after the literal is a `NumberSequence` or otherwise shares vocabulary with the slot before it.

The parser logs a validation warning at construction naming the literal and the slot at risk. This holds whether the trailing slot is required or optional (`{?elevation}` after a required `mark` strands the elevation exactly the same way). The warning is **Editor-only**: it is authoring guidance, and since coverage closed the common case it fires on many grammars that now behave correctly, so it is kept out of player builds and device logs where it would only be suppressed wholesale.

**The check follows what the parser actually compares**, so it covers the hazard in every form it takes:

- **Across commands, not just within one.** Selection runs over every pattern of every command through a single comparison, so declaring the two phrasings as separate intents (`decelerate` and `decelerate_by`) reproduces the hazard exactly. It is warned about.
- **Over a run of required literals, not just one.** Dropping any single word in `decelerate by the {burn_level}` strands the value just as dropping `by` alone does.
- **Over optional forms.** `fire {?quantity} {weapon}` is not literally a prefix of `fire {weapon} at {target}`, but it is once its own optional is omitted -- which is exactly the form the parser matches when no quantity is spoken. Patterns are expanded before comparison, as the eager-flush prefix analysis already does.

The one limit: a pattern carrying more than six optional elements is compared unexpanded, since this scan runs on every parser rebuild an Editor session makes and expansion is exponential. For *this* scan that costs recall on that pattern only. The same bound applies to the scan below, where it costs more, because those forms now decide whether the recogniser warns you and whether it can ask the speaker -- see `KNOWN_LIMITATIONS.md`.

### Do not separate two commands by a single word

If two *different* intents differ at exactly one required word, the parser cannot tell them apart when the recogniser drops it:

```csharp
// Warned about -- one dropped word and registration order picks the intent
new VoxrCommandDefinition("mode_weapons",    new[] { new[] { "switch", "to", "weapons" } })
new VoxrCommandDefinition("mode_navigation", new[] { new[] { "switch", "to", "navigation" } })

// Safe -- the two phrasings differ in TWO places, so losing one word still leaves
// the other to decide
new VoxrCommandDefinition("mode_weapons",    new[] { new[] { "arm", "weapons" } })
new VoxrCommandDefinition("mode_navigation", new[] { new[] { "show", "navigation" } })
```

Say "switch to navigation", lose the last word, and the surviving `switch to` fits **both** patterns exactly equally: same start, same `(1 + 1 + 0) / 3` = 0.67, same consumed span, same literal count. Selection exhausts every key it has and falls through to its last — the order the patterns were registered in — so `mode_weapons` fires because it happens to be declared first. It fires consistently, not randomly, which is what makes it easy to miss in testing and easy to hit in the field.

This is not a scoring bug and no threshold reaches it. The word that would have decided is exactly the word that went missing; the evidence is not weak but **absent**. So there are two things to do about it, and this section covers both: notice the shape before you ship it, and — where you cannot design it away — [ask the speaker](#ambiguous-commands-ask-instead-of-guessing) rather than guess.

**The differing word can sit anywhere.** A word at the *end* is caught by the eager-flush gate's tail rule, which refuses to commit a pattern whose trailing required element never matched. A word in the *middle* clears that rule, because the elements after it still match and the tail check resets:

```
set {ship} mode  on      "set alpha on"  ->  3/4 = 0.75, spans the buffer,
set {ship} level on                          and fits both intents exactly equally
```

**The eager gate refuses to commit on either shape.** When two patterns of *different* intents tie on a buffer and differ only at one required word, firing early would commit a coin flip before the utterance is even over — so the gate declines and lets the buffer run its full window. The same command still fires; it fires at the end of the window rather than immediately.

That does not *resolve* the ambiguity, and it is worth being clear why the wait helps at all — because the obvious reason is the wrong one. Deferring does **not** give the missing word a chance to arrive: speech only ever appends to the buffer, and for a medial drop the position that word would have occupied is already behind the match. It can never land.

What deferring buys is exactly one thing: the decision happens once, at the flush, on a final transcript — **which is where the recogniser can ask you instead of guessing.** Turn `disambiguateSiblingTies` on and it does. Leave it off and the flush picks the first-registered pattern, exactly as it always has.

**What the warning reports, and what it does not.** It fires in the Editor at construction, naming the intents, the patterns as you wrote them, the element they differ at, and the competing values. It is deliberately narrow in three ways:

- **Same-intent patterns are not reported.** Two phrasings of one command dispatch the same intent whichever wins, so the tie is between things you made equivalent on purpose — `set` / `hold` / `keep` / `maintain distance {range}` is not a hazard.
- **Ties that cannot clear `minScore` are not reported.** Losing one required element from a pattern worth `D` leaves `(D − 1) / D`, so a two-element pattern falls to 0.5 — below the default `0.6`, where *both* siblings are rejected and nothing fires. That is a different problem from the wrong command firing, and saying "the wrong intent can fire" about it would be untrue. The threshold is the one you configured, so at `0.4` that same pair *is* live and *is* reported.
- **Ties whose discriminating word is every pattern's *first required element* are not reported.** Dropping that word triggers [the leading-required-miss bar](scoring.md#the-leading-required-miss-bar): whichever candidate wins the round missed its own first required element, so it is barred, the round yields nothing, and no command fires — nor does a disambiguation question open for that set. Saying "the wrong intent can fire" there would be false, as in the case above — though here the reason is positional rather than arithmetic. It takes **every** member of the set: where one pattern is anchored on the discriminator and another is not, the two still tie exactly, registration order can hand the round to the *unbarred* one, and the warning fires as before.

**The second exclusion tracks your threshold; the third reads none at all.** The recogniser hands the parser its configured `minScore` when it builds it, so the second is judged against the value that will actually gate rather than against a copy of the default (#140): lower `minScore` and the short pairs it makes live are reported, raise it and pairs that can no longer fire wrongly go quiet. The third is positional, so it holds at every `minScore` — where the discriminator leads **every** member of the set, no threshold makes the tie live, because whichever candidate wins the round is barred either way. That reach is exact: in a mixed set, where the discriminator leads only some of the members, the tie is live and a lowered `minScore` does reach it. The threshold is read when the parser is built, so an Inspector edit to `minScore` reaches these warnings at the next `RebuildParser` / `Configure` / `SetActiveSets` / `NotifySlotChanged` rather than on the next utterance — unlike the runtime gate of the same name, which is read fresh on every parse.

**Remedies**, in the order worth trying. Note that 2 and 3 are a **fork, not a ladder**: making the discriminator lead *every* pattern in the set means nothing fires on the tie, so there is never a pending for 3 to ask from or for 4 to confirm. Choose between silence and a question; 1 avoids the choice.

1. **Make the two commands differ in more than one element.** The only fix that removes the tie rather than managing it: with two differing words, losing one still leaves the other to decide. Prefer it whenever the phrasing is yours to choose.
2. **Make the differing word *every* pattern's *first required element*.** It has to be every one of them, not just one of the pair: where the discriminator leads them all, dropping it triggers [the leading-required-miss bar](scoring.md#the-leading-required-miss-bar): whichever of the two wins the tie missed its own first required element, so it is barred and the round yields nothing — **nothing fires instead of the wrong thing**, at any pattern length. `weapons mode` and `navigation mode` still tie at `(0 + 1) / 2`, and so do `weapons mode active` and `navigation mode active` at `0.67`; the difference is that neither pair can now fire on the tie. This converts a wrong command into silence, which is a real improvement but not a free one: the speaker must say the command again, it does nothing for an utterance where the discriminator *was* heard, and it forecloses remedies 3 and 4 for that pair. It also **silences the warning above** for that pair, which is correct — nothing can fire, so there is nothing left to report — but means a warning that disappears after you apply this is the remedy landing, not the pair going away.
3. **[Turn on `disambiguateSiblingTies`](#ambiguous-commands-ask-instead-of-guessing) and let the speaker settle it.** The only remedy that keeps both phrasings *and* gets the right command. Needs somewhere to put the question — see below. Note it cannot rescue the case in 2: whichever candidate wins that round is barred, so the round yields nothing and there is no pending to ask from.
4. **Give the more destructive of the pair `requiresConfirmation`**, so a coin flip costs a confirmation prompt rather than an action. Worth doing *alongside* 3, not instead of it: the two combine into "which did you mean?" then "are you sure?".
5. **Where both phrasings must exist verbatim and you cannot prompt, register the safer one first** — the tie-break is deterministic, so first-registered is what fires. This is choosing which way to lose, not a fix.

Remedy 2 is a reversal of earlier advice. Before the bar, moving the difference earlier genuinely did not help — the pair tied identically wherever the discriminating word sat, and a short pair fell under `minScore` only by accident of length. That accident is now a rule, and it holds at every length.

One further warning fires if a discriminating value is also cancel vocabulary. Follow-up handling checks cancel before anything else, so if that ambiguity is routed back to the speaker, answering with that word would cancel rather than choose it. It is judged against *your* `cancelVocabulary` if you set one, and against the defaults (`cancel`, `abort`, `negative`, …) if you did not — so overriding the vocabulary to dodge a collision actually silences the warning, and a collision you introduce *with* an override is reported. It is also only raised for values that could really be offered as an answer, which rules out three shapes: a value whose only same-set partners share its intent is never asked about; neither is a set whose discriminating word leads *every* pattern in it — remedy 2 above bars whichever member wins that round, so no question is ever posed for it; and neither is a set whose tie cannot clear your configured `minScore`, where both members are rejected on score, nothing fires and there is again no question for the answer to be swallowed (#140). The last two are the same conditions the warning above is narrowed by, so applying remedy 2 — or running a threshold the pair cannot clear — silences this warning along with that one.

### Do not leave a bare pattern's tail readable as another command

Sequential extraction offers whatever a winning command leaves behind to the next round, and a leftover tail can match the *tail* of some other intent's pattern — one whose leading word was never spoken. Say **"time to target track one two four four"** at a grammar holding `query_time_to_target : ["time","to","target"]` and `intercept_target : ["intercept","track","{track}"]`, and round 1 fires the query while round 2 finds `track one two four four` matching `intercept_target` minus its verb.

[The leading-required-miss bar](scoring.md#the-leading-required-miss-bar) stops that from firing, and it needs no configuration. But silence is not the same as being understood, and the bar cannot tell "the speaker never said it" from "the decoder dropped it" — so where the tail is a shape your speakers actually produce, fix it in the grammar. Three approaches, in the order worth trying:

1. **Let a legitimate pattern claim the tail.** Give the intent that *owns* those words a phrasing that reaches them: adding `time to target track {track}` as a second pattern of `query_time_to_target` makes the whole utterance one command scoring `1.00`, degrading to `0.80` when the decoder drops `track`. This is the best outcome, because the speaker gets the command they asked for rather than silence.
2. **Register a benign intent for the standalone fragment.** An intent on `["track", "{track}"]` covers the case where the tail arrives alone — after a pause longer than `bufferWindow`, say. It displaces the phantom on **score**, not on registration order, so it does not depend on declaration sequence.
3. **Put `requiresConfirmation` on destructive intents.** This covers the whole class rather than one shape of it, because it diverts on *consequence* rather than on match shape. Worth doing regardless of the other two.

All three work on any version and are worth applying whether or not you rely on the bar.

### Register each intent exactly once

An intent is the identity of a command, and the package treats it as one: **two `VoxrCommandDefinition`s under the same `Intent` are an authoring mistake**, whether they arrive in one `Configure(slots, commands)` call or in two command sets made active together. Both definitions' patterns stay live in the parse — either can win an utterance — but only one of them is reachable *back from the intent*, and the two lookups disagree about which.

```csharp
// Warned about -- one intent, two definitions: both patterns still match, but only
// one definition is reachable back from the intent
new VoxrCommandDefinition("fire_at", new[] { new[] { "fire", "at", "{target}", "now" } }),
new VoxrCommandDefinition("fire_at", new[] { new[] { "fire", "at", "{target}" } }),

// Safe -- the same two phrasings as two patterns of one definition
new VoxrCommandDefinition("fire_at", new[] {
    new[] { "fire", "at", "{target}", "now" },
    new[] { "fire", "at", "{target}" },
})
```

Note what is *not* wrong: selection walks the command list and never consults the intent lookup, so the second definition's patterns are matched and scored exactly like any other — "the second one never fires" is not what goes wrong here. What breaks is everything downstream of the parse, because the two places which resolve an intent back to a definition break the tie in *opposite* directions. The command-set lookup is a dictionary keyed on intent, so the **last** registration wins there; the follow-up re-score scans the command list and stops on the **first**. A `VoxrCommand` carries its `Intent` and `MatchedPatternIndex` but not the command that produced it, so every consumer re-derives the definition from the intent string and they can disagree -- `MatchedPatternIndex` applied to a pattern of a different length, a different unfilled-slot set for a follow-up to chase, a different `allowPartialMatch`, and a different `requiresConfirmation`. That last one is the one to state plainly: with two definitions under one intent, one of them `requiresConfirmation`, whether a destructive command asks before firing depends on registration order rather than on the command that matched.

**Two registrations that are identical are a different mistake, and get a different warning.** If the two definitions the lookups reach are ones no consumer could tell apart -- the same patterns in the same order, the same `allowPartialMatch`, the same `requiresConfirmation` -- then nothing disagrees, because both resolutions land on the same thing. What remains is that only one registration is reachable from the intent and each extra copy adds a parse candidate that ties the original exactly, so registration order breaks a tie between a command and itself. The two usual causes are a set named twice in one `SetActiveSets` call (or in `initialActiveSetNames`), and one command asset placed in two sets that are active together -- neither is caught anywhere else, since `Activate` concatenates the active sets without de-duplicating. The remedy is to remove the duplicate registration; merging patterns does not apply, because there is only one distinct definition.

Per-intent debounce is keyed on the intent too, so duplicate definitions share one cooldown.

The warning names the intent, how many definitions carry it, and the first pattern of each of the two the resolutions reach -- or, for identical registrations, of the one definition involved. Like the two scans above it is **Editor-only**. Intents are compared ordinally, matching both lookups -- `fire_at` and `Fire_At` are distinct commands, not duplicates.

---

## Ambiguous Commands: Ask Instead of Guessing

Everything above stops the recogniser committing to a coin flip early. It does not stop it coin-flipping at the end — the flush still picks the first-registered pattern. **`disambiguateSiblingTies` is what replaces that guess with a question — with one exception: where the discriminating word is **every** competing pattern's **first required element** — two members or ten — dropping it [bars](scoring.md#the-leading-required-miss-bar) whichever candidate wins the round, so nothing fires and no pending opens for that set. That case is remedy 2 above, and this flag does not reach it.** Wherever that exception does not apply — the discriminating word is not **every** competing pattern's first required element — the round can resolve normally — it does when the member the bar does **not** touch is the one registration order hands it to — and a member whose *own* first required element went unheard can then be offered among the choices and fire if it is picked — see [Known Limitations](../KNOWN_LIMITATIONS.md).

**This is independent of `eagerFlushOnCompleteMatch`.** The refusal described above is an eager-gate rule and only applies when you have turned eager flush on; the flag below acts on the *flush* path, which every utterance takes. Eager flush is off by default — that does not exempt you from this hazard, and does not stop the flag fixing it.

```csharp
// Inspector: Follow-Up / Pending Commands > Disambiguate Sibling Ties
set_mode  : ["set", "{ship}", "mode",  "on"]
set_level : ["set", "{ship}", "level", "on"]
```

The speaker says "set alpha mode on". VOSK drops `mode`. With the flag off, `set_mode` fires because it was declared first — and would have fired even if they had said `level`. With the flag on:

1. Nothing fires. `OnCommandPending` raises, carrying the candidate that *would* have fired.
2. `PendingAmbiguity` is non-null, and carries the competing commands with the one word that tells each apart: `mode` or `level`.
3. You prompt however suits your game — this package ships no speech synthesis and no UI.
4. The speaker says **`level`**, one word. `set_level` fires with its slots intact (`ship = alpha`), through `OnCommandConfirmed`, then `OnCommandRecognised`, then `OnCommandsRecognised` (a one-element batch).

**If the chosen command sets `requiresConfirmation`, step 4 asks again instead of firing** — "which?" first, then "are you sure?", which is the only coherent order, since you cannot confirm an intent you have not identified. `OnCommandPending` raises a second time, `PendingAmbiguity` is now null (this question is a confirmation), and the confirm vocabulary resolves it. Worth planning for: remedy 4 above tells you to mark the more destructive sibling `requiresConfirmation`, so taking both remedies together is exactly what produces this two-stage exchange.

The answer needs no grammar work: discriminating values are pattern literals, so the decoder already knows them.

**Off by default, and that is not timidity.** The flag makes an ambiguous utterance fire *nothing* until it is answered. With no `OnCommandPending` subscriber the speaker is never prompted, the pending times out, and the command is lost — worse than the coin flip it replaced. Turn it on when you have somewhere to put the question.

### What answering looks like

- **A discriminating value** picks that choice. Matched as a *whole* utterance, so "set alpha mode on" is a re-utterance that preempts the question, not an answer to it — both work, they just take different routes.
- **Cancel** works, and keeps its precedence. A value that is also a cancel word cancels rather than choosing; the construction warning above tells you when your grammar has one.
- **"Yes" does nothing.** It is not an answer to "which?" — but it is not an abandonment either, so the question stays open for the real answer.
- **Silence** cancels. Even with `pendingTimeoutBehavior = FireAsIs`: there the *intent* is unknown rather than the arguments, and firing the first-registered after a pause is the same coin flip, merely later.
- **Saying it all again** works, and preempts the question. A second *ambiguous* utterance re-asks it. Either way the superseded question is cancelled first, so `OnCommandCancelled` precedes the new command's events -- or the fresh `OnCommandPending`.

### Three or more, and what does not fit

A sibling set is n-ary: `set auto pilot on` / `off` / `standby` offers three choices, and each one-word answer fires its own intent. The runtime offers the winner plus up to four alternatives.

Past that — or where the winner is ambiguous in two different ways at once, or where a pattern carries too many optional elements to analyse fully — some intent that also matched will not be on the list. `PendingAmbiguity.IsTruncated` tells you, so you can word "…or say the whole command again", which is the only way to reach what is missing.

### Push-to-talk: one setting to check

Under push-to-talk, **Cancel Pending On Release** discards the question the instant it is raised — release flushes, and the flush is what creates it. Leave that setting off and the question survives for the speaker to answer on their next press. See [Cancel Pending On Release](push-to-talk.md#cancel-pending-on-release) for the ordering and the timer arithmetic.

---

## Pending Commands

Sometimes a command partially matches (some required slots are unfilled), or needs explicit confirmation before a high-consequence action fires, or cannot be told apart from another command at all. The pending command system handles all three by holding the command in a "pending" state and listening for follow-up speech.

The third kind is [ambiguity](#ambiguous-commands-ask-instead-of-guessing), and it only ever arises with `disambiguateSiblingTies` enabled. Everything in this section applies to it — preemption, cancellation, `CancelPendingCommand()` — **with one exception, called out under Timeout Behaviour below.**

### Slot Resolvers: When the Game Knows What the Speaker Left Out

A captain says "concentrate all fire" and means the target already on the screen. The package cannot know which one that is; the game can. `RegisterSlotResolver` is the hook that lets the game answer for a **required** slot the speaker omitted, at the moment the command is parsed.

The step sits **before** the missing-required-slot ruling. A candidate is offered the question only if it would otherwise have fired -- it has cleared the round's score floor, and on the ordinary path `minConfidence` and its intent's debounce cooldown too -- and its only remaining defect is one or more unfilled required slots. Each of those slots is then offered to the delegate registered for it:

- **Every missing slot resolves** — the values go into the command and it proceeds through the normal gates: confidence, debounce, sibling-tie disambiguation, `requiresConfirmation`. None of them is bypassed or reordered.
- **Any one of them does not** — exactly today's behaviour. The command is refused, or held pending under `allowPartialMatch` with the same unfilled slots, and `OnUnrecognisedSpeech` reports as it always did. Resolution is **all-or-nothing**: a partly-resolved command is never built, so a resolver for one of two missing slots changes nothing at all.

Registering takes effect on the **next utterance**. Unlike a [value provider](#dynamic-slot-filtering) a resolver changes no grammar, so it needs no `NotifySlotChanged()` and no parser rebuild — and the two are orthogonal: a provider decides what the parser will **match**, a resolver fills what the parser did **not** match.

```csharp
recogniser.RegisterSlotResolver("track", request =>
{
    // Slot names are GLOBAL. This delegate is asked about {track} in every command
    // that uses it, including ones you would never want filled silently. Read the
    // request and answer only for the intents you mean.
    if (request.Intent != "concentrate_fire")
        return VoxrSlotResolution.None;

    var designated = TargetingComputer.Designated;
    if (designated == null)
        return VoxrSlotResolution.None;          // nothing obvious — let it ask

    return new VoxrSlotResolution(designated.TrackId, "designated target");
});
```

The request carries `SlotName`, the `Intent` of the command that would fire, and its `MatchedPatternIndex`. `VoxrSlotResolution.None` — or `default`, or a resolution carrying an empty value — all mean "I do not know"; there is no separate flag to set. `UnregisterSlotResolver("track")` removes it and returns whether one was there.

To the handler the filled slot is an ordinary slot. `GetSlot` and `HasSlot` cannot tell it from a spoken one, which is the point — a handler that does not care never learns the difference. A handler that does care asks:

```csharp
recogniser.OnCommandRecognised += cmd =>
{
    string track = cmd.GetSlot("track");               // spoken or resolved, same call
    string why = cmd.GetSlotResolutionReason("track"); // null when the speaker said it
    Readback(why == null
        ? $"Concentrating fire on {track}."
        : $"Concentrating fire on {track} — {why}.");  // why may be "" if none was given
};
```

`cmd.ResolvedSlots` lists every resolver-filled slot with its reason. In the Editor the same fact reaches the [debug window](editor-testing.md#command-debug-window), which prints `filled by resolver` in place of the word span, and the [session log](editor-testing.md#what-is-recorded), where each slot carries `resolved` and `resolvedReason`.

#### What a resolver must not do

The delegate runs **synchronously on the Unity main thread, inside the recognition callback**, so it must be cheap: a delegate that scans the world or blocks delays every recognised command. It is asked at most once per *distinct* question per utterance — the same slot asked about on behalf of two different intents is two questions and both are put.

- **It must not call back into the parse entry points** — `InjectText`, either `Configure` overload, or `SetActiveSets`. Each re-enters the very parse that is asking the question and clears the per-utterance state the outer resolution is still using, which can pair one utterance's slots with another's. Queue the work and do it after the callback returns. This is stricter than the "queue rather than inject" advice for event subscribers, and for a stricter reason: a subscriber re-enters *between* commands, a resolver re-enters inside the machinery building one.
- **`CancelPendingCommand()` is the exception and is safe.** It parses nothing, and both sites that would go on to read a pending re-establish that premise after the resolver returns. Cancelling from a resolver ends the exchange; it does not corrupt the utterance in progress.
- **An exception thrown by a resolver propagates.** The package neither swallows it nor substitutes "none", so a bug in your resolver stays visible instead of reading as a command that quietly refused to fill — the same treatment a slot value provider already gets.
- **The value is not validated.** It is not checked against the slot's registered values, and not filtered through a value provider's active set. A resolver can deliver a value no grammar word could have produced, and the package will pass it through to your handler. That is the price of filling what the parser never matched.

#### Authoring against it

**A round's winner is never asked for its pattern's first required element.** That is structural rather than a rule the resolver machinery enforces: a winner that missed its own first required element is [barred](scoring.md#the-leading-required-miss-bar) before any command is built, so by the time there is something to offer a resolver, nothing of that shape is left. A tied sibling rival is never offered resolution at all, for the same reason read the other way — a rival did not have to survive the bar to exist, so resolving one *could* supply the anchor the bar refused. Either way, you cannot open "self destruct" by saying nothing.

**Registering a resolver changes the score; resolving does not.** A required slot whose name has a registered resolver is [left out of the score when it is missed](scoring.md#a-missed-slot-the-game-can-fill-costs-nothing) — nothing in the numerator, nothing in the denominator — so a short order whose only gap is that slot clears the gate at the score of what was actually said, and the resolver is asked. The score is fixed when the utterance is parsed: the command your resolver fills and the same command it declines carry the same `Score`. Counting `D` **required** elements in the matched pattern, every other one of them spoken:

| The speaker omits | With a resolver registered for the slot | Clears the default `minScore` of 0.6 at | With none registered |
|---|---|---|---|
| the slot only | `(D − 1) / (D − 1)` = `1.00` | every `D ≥ 2` | `(D − 2) / D`, at `D ≥ 5` |
| the slot *and* the literal that introduced it | `(D − 2) / (D − 1)` | `D ≥ 4` | `(D − 3) / D`, at `D ≥ 8` |

So `launch missiles target {track}` spoken as "launch missiles" scores `(4 − 2) / (4 − 1)` = **0.67** with a `track` resolver registered and reaches it; without one it scores `(4 − 3) / 4` = **0.25** and the score gate refuses it before any resolver could be asked. `gunnery concentrate all fire on {track}` spoken as "gunnery concentrate all fire on" scores `5 / 5` = **1.00**, and with the "on" dropped too, `4 / 5` = **0.80**. Unregistering takes effect from the next utterance, and the slot is charged again.

**Everything else still costs what it did.** A dropped literal, a missed slot with no resolver, and words the pattern leaves unexplained are all charged, and any of them can still hold a candidate under `minScore`, where its resolver is never asked. The second row has no slack at `D = 4`: one unexplained word on top of it drops the score to `2 / 4` = `0.50`. Your levers on that are **pattern length** and a **lowered global `minScore`** — there is no per-slot or per-command threshold — and making the introducing literal optional, which turns the second row into the first: `launch missiles ?target {track}` spoken as "launch missiles" scores `2 / 2` = `1.00`. **A resolvable slot that never fires is almost always a candidate held under the gate by something else in the utterance**, not a resolver that was asked and declined — compare the logged score against `minScore` before touching the resolver.

**A slot-less sibling still wins, and no resolver is asked.** Keep `intercept track {track}` beside `intercept track {track} {burn_level}` with a `burn_level` resolver registered, and "intercept track alpha" scores `1.00` on both. Selection then prefers the candidate with [fewer exempted slots](scoring.md#3-selection-which-candidate-wins), whichever was declared first: the slot-less pattern wins, is complete, and fires as spoken, and the game is never asked for a burn level nobody mentioned. So the sibling is now a choice rather than a workaround. Keep it where the short form must never consult the game; drop it to hand the short form to the resolver — one path for every elided order, with `ResolvedSlots` and the reason on record, and pending or rejection when the game declines.

**An elided command never fires early.** With eager flush on, a command still missing a required slot is never committed before the flush, whether or not a resolver is registered for the slot; the resolver is asked at the flush, and the command fires then if it fills. Expect a full `bufferWindow` of latency on every short order a resolver completes.

**A resolver for an anchor slot changes nothing about the first limit above.** A pattern that opens with the slot, spoken without it, is still barred, and the resolver is not asked.

**A short order can fire on very few words, and that is accepted.** A pattern whose unspoken elements are all resolver slots scores `1.00` at any length: with a `weapon` resolver registered, "shoot" alone scores `1 / 1` against `shoot {weapon}`, and the game is asked which weapon. That is ellipsis working as designed, bounded by four things — the bar means the pattern's anchor was spoken, the confidence gate still applies, registering is your opt-in, and your resolver can decline per intent. Return `VoxrSlotResolution.None` for any intent that must not fire on a thin order. [Known Limitations](../KNOWN_LIMITATIONS.md) records the exposure.

### Partial Match with Follow-Up Slot-Fill

Set `allowPartialMatch: true` on a command definition to let it enter pending state when matched with unfilled required slots, instead of being refused. The diversion is decided by completeness alone, independently of `minScore` -- a command scoring `0.8` with a missing argument routes to pending exactly as a sub-threshold one does. One thing is consulted before completeness: [the leading-required-miss bar](scoring.md#the-leading-required-miss-bar). A winner that missed its own first required element is refused outright, so it never reaches this diversion at any score.

```csharp
var launchCmd = new VoxrCommandDefinition("launch_weapon",
    new[] { new[] { "launch", "{weapon}", "target", "{target}" } },
    allowPartialMatch: true);
```

If the user says "launch missiles" without specifying a target, the command enters pending state and `OnCommandPending` fires. The system then listens for follow-up speech. If the user says "hotel one" within the `pendingTimeout` window, the target slot is filled and the command fires via `OnCommandConfirmed`, then `OnCommandRecognised`, then `OnCommandsRecognised` (a one-element batch).

**Several missing slots take several utterances if they have to.** Follow-up speech fills the unfilled slots in pattern order and stops at the first one it cannot find, so an utterance that answers only part of what is missing leaves the command *still pending* — with what it just filled kept, and `OnCommandPending` fired again carrying the updated command. It fires only once no required slot is left. A prompt driven off `OnCommandPending` therefore sees each fill as it lands and can name what is still outstanding. Nothing is lost by answering one slot at a time, and each fill restarts the `pendingTimeout` window: `pendingTimeout` bounds how long the command waits for *you*, so answering buys another window rather than eating into a fixed one. What ends a stalled exchange is silence — the first window nobody answers. The same restart applies when the last slot lands on a command that also sets `requiresConfirmation`: the confirmation stage begins its own window.

```csharp
commandRecogniser.OnCommandPending += cmd =>
    Debug.Log($"Waiting for: {cmd.Intent}");

commandRecogniser.OnCommandConfirmed += cmd =>
    Debug.Log($"Confirmed: {cmd.Intent} target={cmd.GetSlot("target")}");

commandRecogniser.OnCommandCancelled += cmd =>
    Debug.Log($"Cancelled: {cmd.Intent}");
```

### Explicit Confirmation

Set `requiresConfirmation: true` to require the user to say a confirmation phrase before the command fires, even when fully matched.

```csharp
var selfDestruct = new VoxrCommandDefinition("self_destruct",
    new[] { new[] { "self", "destruct" } },
    requiresConfirmation: true);
```

After saying "self destruct", the command enters pending state. The user must say "confirm" (or another confirm phrase) to fire it, or "cancel" to discard it.

Default confirm vocabulary: "confirm", "affirmative", "yes", "go ahead", "do it". Default cancel vocabulary: "cancel", "abort", "negative", "belay that", "never mind". Override these with the `confirmVocabulary` and `cancelVocabulary` Inspector arrays on `VoxrCommandRecogniser`. The *matcher* reads the live arrays on every utterance, so a changed vocabulary is honoured immediately. What is frozen when the parser is built: the construction-time cancel-collision warning's copy of the cancel vocabulary, the `minScore` both that warning and the sibling warning beside it are judged against, and `disambiguateSiblingTies` (in a player build -- the Editor records ties regardless). And the decoder *grammar* learns new words only when it is rebuilt -- `Configure`, `SetActiveSets`, or `RebuildGrammar` -- so a novel overridden word is matched as an answer at once but may not be *decodable* until then.

Follow-up speech is checked against a live pending in a fixed order: **cancel first** (under every reason -- a cancel word always cancels), then a disambiguation choice, then a confirm phrase, then slot-fill. Because confirm outranks slot-fill, a confirm phrase also resolves a pending command that is waiting on slots rather than on confirmation — see below.

### Combined Partial + Confirmation

A command with both `allowPartialMatch` and `requiresConfirmation` goes through two pending stages: follow-up speech fills missing slots first; once nothing required is left, the confirmation stage begins with a fresh `pendingTimeout` window. A confirm phrase spoken *during* the slot-fill stage does not skip to stage two -- it fires the command immediately, as it stands, absent slots and all (see [the two ways an incomplete command still fires](#the-two-ways-an-incomplete-command-still-fires)).

### Timeout Behaviour

Configure `pendingTimeout` (default 5s) and `pendingTimeoutBehavior` on `VoxrCommandRecogniser`:

- **Cancel** (default) -- the pending command is discarded and `OnCommandCancelled` fires.
- **FireAsIs** -- the pending command fires with whatever slots were filled, even if some are still missing.

**`FireAsIs` does not apply to a pending ambiguity, which always cancels.** The two settings answer different questions: `FireAsIs` means "the command is known, fire it with what I have", and under an ambiguity the *command itself* is what is unknown. Firing the first-registered candidate after a pause would be the same coin flip the question was asked to avoid, arriving later.

### The two ways an incomplete command still fires

A command missing a required argument does not fire on the ordinary path -- unless a [slot resolver](#slot-resolvers-when-the-game-knows-what-the-speaker-left-out) supplies the value from game state first. Without one -- or where it declines -- it is refused outright, or, with `allowPartialMatch`, held pending for slot-fill. (A third case reaches neither branch: a winner that missed its *first required element* is [barred](scoring.md#the-leading-required-miss-bar) before completeness is consulted, so it is not rejected for incompleteness and not held pending either — the round simply yields nothing.) Two opt-ins deliberately override the ordinary path, and both hand your handler a command with arguments absent:

- **Confirming a partial match.** Saying a confirm phrase while a command waits for slot-fill fires it as it stands. The confirm check runs before slot-fill, and it is taken at face value — the user has been shown what is missing (via `OnCommandPending`) and said go anyway.
- **`FireAsIs` on timeout.** The name is the contract: whatever was filled when the window closed is what fires.

**Both have the same precondition: `allowPartialMatch`.** Only a partial-match pending ever holds a command with a required slot still absent — a pending that is merely awaiting confirmation was complete when it entered, because the completeness rule refused it otherwise. So `pendingTimeoutBehavior = FireAsIs` on its own cannot fire an incomplete command; it needs a command that opted into partial matching to have one to fire.

Set `allowPartialMatch` on a command and its handler **must** tolerate every required slot being absent — via a confirm phrase, which needs no second opt-in, or on timeout if `pendingTimeoutBehavior` is `FireAsIs`:

```csharp
commandRecogniser.OnCommandConfirmed += cmd =>
{
    // Do not assume a slot is present just because the pattern requires it.
    if (!cmd.HasSlot("target")) { PromptForTarget(); return; }
    Launch(cmd.GetSlot("target"));
};
```

Test with `HasSlot`, not with the value: `GetSlot` returns `string.Empty` for a slot that was never filled, so a null check will not catch it.

**One more route hands your handler a slot the speaker never said -- and neither test above sees it.** Where a [slot resolver](#slot-resolvers-when-the-game-knows-what-the-speaker-left-out) filled it from game state the argument is not *absent* but *present and unspoken*: `HasSlot` is true and `GetSlot` returns the value. `GetSlotResolutionReason(name)` is what tells the two apart -- non-null means the game supplied it, `null` means the speaker did.

### Preemption

If a new complete command is recognised while a command is pending, the pending command is cancelled and the new command fires normally. This prevents stale pending commands from blocking normal operation.

The order is worth knowing for prompt UIs: the superseded pending is cancelled *first*, so `OnCommandCancelled` fires before the new command's events -- and before the fresh `OnCommandPending` when the new utterance is itself ambiguous or incomplete. An *incomplete* new command whose definition does **not** allow partial matching never preempts: taking a half-finished command away to put nothing in its place would be a loss, so the live pending stays. An incomplete command that *does* set `allowPartialMatch` enters pending itself and displaces the old one -- cancel first, as above. An utterance whose only winner was [barred](scoring.md#the-leading-required-miss-bar) does not preempt either, for the same reason and by the same general rule: it produces no accepted command, so there is nothing to put in the pending's place. It also does not cancel a live pending or interrupt follow-up slot-fill.

### Grammar Integration

Confirm and cancel vocabulary is merged into the VOSK grammar JSON **word by word**, so it is recognised reliably in grammar mode. A multi-word phrase like "belay that" contributes `belay` and `that` as individual entries -- unlike pattern literals, follow-up phrases get no multi-word phrase entry to bias their word order (see [What the grammar contains](#what-the-grammar-contains)). An overridden vocabulary is merged the same way, so a novel phrase of your own is decodable too. The two layers treat an override differently: the *matcher* uses your arrays **instead of** the defaults, while the *grammar* keeps the default words **alongside** yours -- so a default word stays audible to the decoder even though it is no longer accepted as an answer.

### Programmatic Control

Call `CancelPendingCommand()` to cancel the pending command from code (e.g. on a scene transition or mode switch). Check `HasPendingCommand` and `PendingCommand` to inspect the current pending state, and [`PendingAmbiguity`](api/data-types.md#voxrpendingambiguity) to tell an ambiguity from a confirmation — `OnCommandPending` carries no reason of its own, so that property is how you know which question you were asked.

Two lifecycle interactions worth knowing:

- **Reconfiguration cancels a live pending.** `Configure` (either overload), `SetActiveSets`, and disabling the component all discard the pending command and raise `OnCommandCancelled` -- so a mode switch mid-confirmation produces a cancellation your handler should expect.
- **`RebuildGrammar()` defers while a command is pending.** Rebuilding the decoder grammar would destroy the utterance the pending is waiting on, so the rebuild is queued silently and applied when the pending resolves. A `RebuildGrammar()` call that appears to do nothing is usually this.

---

## Unrecognised Speech

When speech passes through the pipeline but no command is produced, `OnUnrecognisedSpeech` fires with the raw transcript. This happens in five situations:

1. **No pattern match** -- the parser could not match any command pattern against the transcript.
2. **Every match fell under `minScore`** -- patterns matched, but no candidate scored high enough to fire.
3. **A match was missing a required argument** -- the command may have scored well, but a required slot went unfilled and the command does not set `allowPartialMatch`. The completeness rule is independent of score, so this is the one case where "unrecognised" does not mean "scored badly". A registered [slot resolver](#slot-resolvers-when-the-game-knows-what-the-speaker-left-out) is consulted before that ruling, so reaching this reason with one registered means either that the resolver declined a slot, or -- the commoner case -- that the candidate never cleared `minScore` and so was never offered the question.
4. **The winning candidate's first required element was never heard** -- the round's winner was [barred](scoring.md#the-leading-required-miss-bar). It may have scored well above `minScore`; the refusal is positional, not arithmetic. The round does leave a session-log attempt behind, flagged `barred`, so the pattern it matched and the score it reached are both on the record.
5. **A follow-up fill was refused for re-scoring at or below zero** -- follow-up speech completed a pending command, but the re-score landed at or below zero, so the same floor the flush paths apply refused it (see [the session-log table](scoring.md#reading-a-session-log)). The pending is left standing. Reaching this at all means two definitions share one intent.

It does **not** fire in three others: a candidate rejected by `minConfidence`, one suppressed by `commandCooldown` debounce, or one diverted to a pending of **any** kind -- partial-match, confirmation, or disambiguation alike. The first two are silent on the reasoning that the user did say a valid command, just not confidently or not soon enough after the last one. A pending is silent because telling you the speech was not understood, in the same frame you were asked to prompt the speaker about it, is a contradiction: the prompt is the recogniser saying it understood enough to ask ([#133](https://github.com/jinwoo1601/VoXR-Speech-Recognition/issues/133)). See [the gates](scoring.md#what-onunrecognisedspeech-actually-means) for the full table.

The `string` parameter is the full buffered transcript (after utterance merging), exactly as VOSK transcribed it.

### When it does not fire

- If `Configure` has not been called -- or the set-based `Configure(slots, sets)` overload was called without a following `SetActiveSets()` -- speech is silently dropped and no events fire.
- If speech arrives during a grammar rebuild (stop/set/start cycle), it is discarded before reaching the parser.

### Common uses

**Diagnostics and tuning** -- Log unrecognised speech to identify patterns that need adding, thresholds that need adjusting, or VOSK transcription issues:

```csharp
commandRecogniser.OnUnrecognisedSpeech += text =>
{
    Debug.Log($"[VoXR] Unrecognised: \"{text}\"");
};
```

**Player feedback** -- Show a subtle UI hint so the player knows they were heard but their words didn't match a command:

```csharp
commandRecogniser.OnUnrecognisedSpeech += text =>
{
    hudController.ShowTransientMessage("Command not recognised");
};
```

**Dynamic slot interaction** -- When a value provider excludes a target, speech that names the excluded target fires `OnUnrecognisedSpeech` instead of `OnCommandRecognised`. You can use this to explain *why* the command failed:

```csharp
commandRecogniser.OnUnrecognisedSpeech += text =>
{
    if (text.Contains("target"))
        hudController.ShowTransientMessage("Target not available");
};
```

That recipe assumes the command leaves `allowPartialMatch` off, which is the default. With the flag **on**, an excluded value is an unfilled required slot, so the utterance opens a slot-fill pending and is *not* reported unrecognised -- put the same message on `OnCommandPending` instead, testing the pending command with `HasSlot("target")` to see which argument went missing.

### Relationship to other events

`OnUnrecognisedSpeech` and `OnCommandRecognised`/`OnCommandsRecognised` are mutually exclusive per utterance: a transcript that produces at least one accepted command never also fires `OnUnrecognisedSpeech`.

The converse does not hold. A transcript that produces *no* accepted command is silent when a candidate was filtered by `minConfidence`, suppressed by debounce, or diverted to a pending of any kind, so "no command fired" and "`OnUnrecognisedSpeech` fired" are not the same condition.

---

## Grammar Mode vs Free Speech

By default, `VoxrCommandRecogniser` constrains VOSK's decoder to only the words that appear in registered commands and slots. This is **grammar mode**, and it dramatically improves recognition accuracy for command-driven UX.

Enabling **Free Speech Mode** in the Inspector disables the grammar constraint, allowing VOSK to recognise any word in its vocabulary. Command matching becomes best-effort.

### What the grammar contains

The grammar is not just a bag of words. Each **contiguous run of required literals** in a pattern, and each **multi-word slot value or alias**, is emitted as a single multi-word entry, alongside the individual words:

```csharp
new[] { "close", "distance", "{range}", "target", "{target}" }
// phrase entries: "close distance" (a one-word run like "target" yields none),
// plus the single words "close", "distance", "target",
// plus each {range}/{target} surface form ("safe range", "hotel one", ...)
```

VOSK charges one language-model transition per entry, so a three-word entry costs one transition where the same three words cost three. That makes the order you declared the cheaper path through the decoder's search, which is what stops in-grammar words substituting freely for one another -- `switch to navigation` no longer decodes as `switch two navigation`.

Three things worth knowing when you author patterns:

- **A slot or an optional literal ends a run.** Neither is guaranteed to be spoken, so the words either side of it are not reliably adjacent and are never welded together. Literals stranded alone between two slots get no phrase protection -- that is one more reason to prefer runs of required literals over lone function words (see [Known Limitations](../KNOWN_LIMITATIONS.md)).
- **A digit said twice has its own entry.** With any `NumberSequence` slot the grammar also holds "zero zero" to "nine nine". Without them VOSK has never seen a digit follow itself, so "one two eight eight" came back as "one two eight". Other digit pairs get no entry; all hundred measured worse than these ten.
- **The single words are still there.** The phrase entries bias the decoder; they do not forbid anything. An utterance the VAD splits mid-phrase still decodes as fragments, and the parser's sliding start reassembles what it can.

This is automatic -- there is no setting, and nothing about your pattern or slot declarations changes.

In the Windows Editor, every word the grammar emits, apart from the package's own `[unk]` token, is looked up in the loaded model's vocabulary at the moment the grammar is handed to the model, and any word the model does not know produces a Console warning naming it. The check exists because the decoder drops an unknown word *silently* -- it is simply not in the model, so no phrase that needs it can ever be recognised, and nothing in the transcript says why. The warning is advisory only: the grammar is still applied unchanged. See [Known Limitations](../KNOWN_LIMITATIONS.md#abbreviations-and-letter-sequences-map-to-unk) for the two remedies -- spell the phrase out in the slot value, or add a phonetic alias.

### When to use each mode

| | Grammar Mode (default) | Free Speech Mode |
|---|---|---|
| **Accuracy** | High -- VOSK only considers in-vocabulary words | Significantly lower for commands -- homophones and uncommon words break frequently |
| **Vocabulary** | Limited to words in your commands and slots | Unrestricted |
| **Best for** | Voice commands, menu navigation, game controls | Dictation, note-taking, chat, any feature that needs arbitrary text |
| **NumberSequence** | Reliable -- digit words are constrained | Unreliable -- "two" becomes "to", "orient" becomes "korean" |
| **False matches** | Possible from noise (grammar must pick *something*) | Fewer false matches, but fewer true matches too |

### Recommendation

Use grammar mode (the default) for all command-driven features. Only enable free speech when your feature genuinely needs arbitrary vocabulary, and accept that command matching will be best-effort in that mode. **The mode is an authoring-time choice, not a runtime switch**: `freeSpeechMode` is a serialized Inspector field with no public accessor, and the command layer never lifts an applied grammar itself -- treat the mode as fixed. (The low-level escape hatch exists: `VoxrSpeechRecogniser.SetGrammar` with an empty grammar, while stopped, puts the *decoder* in free dictation -- but the command recogniser re-applies its grammar on its next rebuild, so it is not a supported mode switch.)

---

## See Also

- [Matching and Scoring](scoring.md) -- The score formula, coverage, selection order, gates, and eager-flush verdicts in full
- [Command Sets](command-sets.md) -- Group commands into switchable named sets for mode-specific grammars
- [Number Parser](api/number-parser.md) -- Convert a `NumberSequence` slot's spoken words into an integer
- [Inspector Authoring](inspector-authoring.md) -- Define commands and slots with ScriptableObject assets instead of code
- [Editor Testing](editor-testing.md) -- Test commands with the debug window, session debug log, text injection, and batch runner
- [Known Limitations](../KNOWN_LIMITATIONS.md) -- VOSK model quirks, homophones, and recognition edge cases
