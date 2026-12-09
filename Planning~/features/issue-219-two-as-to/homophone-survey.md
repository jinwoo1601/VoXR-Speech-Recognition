# issue-219: survey of sound-alike misfires in The Long Burn (TLB)

Round 2, 2026-12-09. Nothing here is locked. The human asked for every instance of
to/too/two and four/for being confused in TLB (`D:\Workspace\VR FTL-Like 3`), each
one classified, to see whether a more general fix exists.

## Sources and method

- **Session debug logs.** There are 63 `session-*.json` files: `Library/VoxrDebugLogs` plus the wiki's
  `raw/features/*/sitting-logs`. With the copies in the tree `off-rim-contact-markers` that makes 115
  files, and after removing duplicates by timestamp and text, **562 utterances** from 2026-08-30 to
  2026-12-04. I scanned them with scripts. Every count below comes from those scans.
- **The VoXR bench on TLB's grammar** (`raw/features/voxr-main-trial/bench`, 2026-12-03). This was TTS
  only: 73 cases, 2 setups. Final transcripts were compared word by word with the expected ones. Only
  one voice's word-by-word log is kept per setup.
- **Docs.** Memory notes, wiki sitting records, ADRs, `scratch/` and `Design/` were read by a
  subagent and spot-checked here (`maneuvering/architecture.md:409-412`,
  `scratch/voxr-package-recommendations.md:71-72`). These cover the July sittings, which have no JSON
  logs.
- **HelmLogs** hold no transcripts, only simulation orders, so they were left out.

## The confusions seen

Two directions of the same sound-alike set:

| spoken | decoded as | where |
|---|---|---|
| two | to | inside a number (slot breaks) |
| to | two | in a literal (`orient to heading`, `time to overshoot`, `range to track`, `set pdc to`, `close to`) |
| four | full, forward | inside a number |
| full | four | literal (`full stop` → `four stop`, `all ahead full` → `all ahead four`) |
| five | fire | inside a number |
| one | on | at the end of a number |
| all | full | literal (`all stop` → `full stop`) |

The decoder only ever emits grammar words, so a pair matters only when both words are in the
grammar. TLB's grammar holds `to`, `for`, `full`, `forward`, `fire`, `on` and every digit.

## Classes

### C1. A digit inside a number heard as a non-digit word: the slot breaks and nothing fires

The consumer can't patch this, because the slot's words come from the decoder. This is #219.

| date | decoded | was | outcome |
|---|---|---|---|
| 2026-10-12 | `close two three clicks on track one two four full` | four→full | nothing (0.56) |
| 2026-10-16 | `close two fire` | five→fire (and to→two) | nothing |
| 2026-10-22 | `close two five clicks on track one two zero on` | one→on | nothing (0.45) |
| 2026-11-02 | `heading two two fire plus zero five` | five→fire | nothing |
| 2026-11-02 | `heading one three five minus forward zero` (doc) | four→forward, at the **start** of the `mark` slot | nothing (0.40) |
| 2026-11-10 | `match velocity track one to eight eight` | two→to | nothing (0.25) |
| 2026-11-10 | `match velocity track one two full four` | four→full | nothing |
| 2026-12-03 | `range to track one to four four` ×3 | two→to | nothing (0.33) |
| 2026-12-03 | `range to track one to zero one` | two→to | nothing (0.25) |
| 2026-12-03 | `range to track one forward zero zero` | four→forward | nothing (0.25) |
| 2026-12-03 bench | am_michael: `… track one two four full` | four→full | MISS at pauses ≥ 0.45 s |

That is **13 live utterances** (two→to 5, four→full 2, four→forward 2, five→fire 2, one→on 1), plus one
on the bench. In the bench's partial transcripts, "two"→"to" inside track numbers also shows up on 10 of
the positive cases, but the final transcript corrects it every time. Measured against the number of
times each digit appears after another digit in the logs:

| digit | right | sound-alike | rate |
|---|---|---|---|
| two | 166 | 5 | 2.9 % |
| four | 121 | 3 | 2.4 % |
| five | 16 | 1 | 5.9 % |
| one | 88 | 1 | 1.1 % |

### C2. A literal heard as its digit sound-alike, rescued by a consumer twin

Of the fires whose pattern holds a to/two literal, **36 of 106 (34 %)** arrived as "two" and fired
only through a hand-written twin. For `full stop`, **4 of 8** arrived as `four stop`. The bench's
final transcripts show the same on TTS: `range to track`, `set p d c to` and `time to overshoot` all
decoded with "two", and all three fired through twins. In the docs: Block M on 2026-08-19, "two" in 5
of 7 utterances ("without the duplicate those five orders fail outright"), and 3 more on 2026-08-30.

The choice depends on the phrase, and the twin isn't what decides it. From 2026-08-30 until ADR-0060
(2026-11-02), both `orient to/two heading` and `orient to/two track` had twins
(`maneuvering/architecture.md:411`). Even so:

| phrase | decoded "to" | decoded "two" |
|---|---|---|
| orient to heading | 2 | 22 |
| orient to track | 35 | 0 |
| time to overshoot | 0 | 6 |
| time to target | 26 | 0 |
| close to … clicks | 2 | 5 |
| range to track | 2 | 1 |

So the confusion depends on the sounds around it and can't be predicted per phrase. TLB's answer was a
twin for **every** "to" (`voice-command-grammar.md:217`) and a rule never to prune them
(`architecture.md:411`).

### C3. A literal sound-alike with no twin, or a twin that was vetoed: nothing fires

| date | decoded | outcome | TLB's fix |
|---|---|---|---|
| 2026-07-23 | `orient two track …` at confidence 0.39 | vetoed by minConfidence 0.4 | minConfidence → 0.30 (#8) |
| 2026-07-23 | `all ahead four` | not recognised | phrase retired |
| 2026-07-26 | `four stop` ×3 | full stop never ran that session | `four stop` twin added (#28) |

### C4. A sound-alike lets a retired or different phrase fire

| date | decoded | fired |
|---|---|---|
| 2026-10-21 | "all stop" → `full stop` ×2 | full_stop, which broke off the intercept |
| 2026-11-02 | `[unk] two heading two seven zero plus three zero` | orient_to_heading through the live `heading …` |
| 2026-11-02 | `closure two fifteen clicks track one two four four` | query_closure |
| 2026-11-03 | `four two heading two seven zero plus three zero` | orient_to_heading at 0.80 |
| 2026-12-03 | the same retired "orient to heading" phrase | false fire in all 6 bench runs; caught live by TLB's `HelmRetiredPhraseGuard` |

TLB answered with a guard in its own code (2026-11-04) that answers "Say again" when two/to comes
before the lead word. These are mostly people saying retired phrasings. The sound-alike only decides
which live phrase they snap to.

### C5. The confidence side effect

"Two" decodes at about 0.5 in every utterance that holds it. Aggregate confidence is the minimum over
the matched span, so every order addressed to a track runs at 0.5. That's why TLB lowered minConfidence
to 0.30 and recorded "never above 0.5" (`architecture.md:410`). This matches the VoXR
KNOWN_LIMITATIONS entry "'two' consistently scores low confidence".

### Outside the digit family (same mechanism, not counted above)

port/report (`thrusters report`), "close to" → `half closure`, "point us at" → `point our set`,
"drive standard" → `hundred` / `five standard`, "starboard" → `stop forward`. In each, the closed
vocabulary snaps speech to the nearest phrase in the grammar.

## What TLB has spent on this

- **Twins.** Up to 12 at once (`orient`, `close`, `range`, `time` ×2, `set burn`, `set pdc` ×2,
  `four stop`); 6 commands still carry them. There's a "never prune" rule.
- **Retired or reworded phrases.** `all stop` and `all ahead full` were dropped, `point us at` was
  retired (ADR-0033), and the orient/close twins went with ADR-0060.
- **Settings.** minConfidence was lowered to 0.30 and capped at 0.5.
- **Code.** `HelmRetiredPhraseGuard` was added to the game.
- **A request to VoXR.** TLB already asked for this on 2026-07-28, as "First-class homophone
  equivalence … would collapse dozens of duplicate patterns project-wide"
  (`scratch/voxr-package-recommendations.md:71-72`).

## The general fix

C1, C2 and C3 are one problem seen from two sides. The decoder swaps a word for its sound-alike, and
the matcher compares words exactly. Twins fix the literal side by hand, one phrase at a time, and
nothing can fix the slot side. The data shows the swap can't be predicted per phrase. A general fix
therefore belongs in VoXR's matcher, not in any one consumer's grammar.

**Option E — one sound-alike table, used at match time on both sides (recommended to take forward).**

- *Literal side.* A pattern literal also matches its sound-alike token (`to` matches `two`/`too`,
  `for` matches `four`, `full` matches `four`). This replaces every hand-written twin. It does not
  change the grammar sent to the decoder, so the decoder's behaviour is untouched.
- *Number-slot side.* Inside a digit run, a sound-alike token counts as its digit (`to` → two,
  `for`/`full`/`forward` → four, `fire` → five, `on` → one). The value is normalised to digit words so
  `ParseDigitSequence` works, and `RawText` keeps what was heard. It doesn't apply where the pattern's
  next literal is that same word, which keeps `set {a} to {b}` working.
- *Scope.* Only pairs whose two words are both in the active grammar are live. VoXR can work them
  out when it builds the grammar and list them in the Command Debug window or as a validator note. A
  consumer could add pairs, such as TLB's `forward`, or turn one off.
- *What needs deciding.*
  - Whether a match through a sound-alike scores as a full match or a little less. This touches
    TLB's false-accept risk: `four stop` already scores 1.000 today.
  - What it does to the eager gate's prefix and terminal checks (explore.md round 1).
  - Whether the table is fixed or per model.
  - The slot-start case seen on 2026-11-02 (`minus forward zero`): A1's "never at the start of the
    slot" rule would miss it.
- *How it would be proven.* Parser tests on every C1 and C2 transcript above. A sweep over VoXR's own
  corpus showing nothing that matches today gets worse. TLB's bench with its twins removed should give
  the same results as with them in. That last one needs either #208 or TLB's own copy of the rig.

**Other options, for comparison.**

- **A1 (round 1).** A narrow slot-side rescue. It's a subset of E and fixes the reported case only.
- **B (round 1).** Digit-pair grammar phrases. This only nudges the decoder, on the slot side only,
  and nothing can measure it yet.
- **N — decoder alternatives.** Ask Vosk for its n-best list (`set_max_alternatives`) and match
  against each. That is general without needing a table, but it is a native-bridge change (on the
  hold-list for a Quest check). It is unmeasured, and it costs on every decode. Nothing in VoXR uses
  alternatives today.
- **Docs only.** Write the TLB lessons into KNOWN_LIMITATIONS: twin every "to", and never put a "to"
  next to a number slot. That's the status quo, and it doesn't fix C1.
