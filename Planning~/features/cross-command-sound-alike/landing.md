# Landing note: cross-command-sound-alike

**Why.** Sound-alike matching is on by default. Within one utterance, a pattern reading a word through a pair could take a word that another command needed, so a command that fires with the switch off stopped firing with it on (item `sound-alike-matching-follow-up-1`, ruling R4). This is for game developers using VoXR and for their players: leaving the switch on can no longer cost a command.

**What changed.**
- **Two extractions.** When the utterance holds the heard word of a live pair, the parser also extracts it exactly, through a second, quiet parser built with the switch off. Per intent it counts the commands scoring at or above `minScore`, after admission and the bar. If the extraction through pairs returns any exact intent a different number of times, it keeps the exact extraction whole (adr-0013, adr-0014). A lean, allocation-free count decides; the full exact extraction runs only on a fallback.
- **Eager gate.**
  - A buffer that falls back as it stands gets the switch-off verdict.
  - Otherwise a `Commit` whose winner took a pair becomes `None` if a heard word in its span could, read exactly, begin a pattern.
- **Record.** The Command Debug window and the session log (`soundAlikeFallback`, `schemaVersion` 6) record each fallback.
- **Rig.** The rig gains `--fuzz`.
- **Docs.** The KNOWN_LIMITATIONS entry, the guide, `scoring.md` §4 and §6, `editor-testing.md` and the CHANGELOG are updated.

**Scope.** No change to the decoder grammar, scoring, selection keys, guards, pairs, the switch, the four readings, settings or public API. Within-pattern shapes are unchanged.

**Rulings (2026-12-10, "A10 wins, and count at minScore").**
- The comparison counts commands at or above `minScore`, so A8's invariant is measured at that level. Read literally, at the level of every returned command, the count is 7,574 on seed 7 and 7,128 on seed 11.
- Two existing eager assertions moved from `HoldExtendable` to `None`: "go to" in `A9_PrefixCheck` and "call two" in `A9_SlotStartCheck`.

**Trade-offs.**
- **A rescue can go silent.** The fallback is whole, so a rescue in an utterance that also holds a loss goes silent, as it would with the switch off. On the fuzz (random grammars seeded with pair words, so rates far above real use), 4,376 of 10,674 fallbacks on seed 7 returned through the pairs an intent the exact extraction lacked; seed 11 gave 4,538 of 10,615.
- **The `minScore` compared is the build-time one.** A change during Play Mode reaches the comparison at the next parser build. `minConfidence` is not compared.
- **The hold costs latency.** It errs toward holding, so some buffers wait the full `bufferWindow`. A command an eager commit already fired is not revisited: on the fuzz, 115 of 492 pair-taken prefix Commits on seed 7, and 108 of 522 on seed 11, were followed by a fallback that dropped that command.
- **The record is always written.** `soundAlikeFallback` is always in the log, empty unless the parse fell back (JsonUtility writes every field).
- **Parse cost.** With the switch on, a parse costs one more extraction count on most utterances (A18 below). The parser also builds a second instance at each parser build.

**What it could break.**
- Players get more eager-commit latency on buffers where a pair-taken word could begin another pattern.
- A consumer parsing the session log by `schemaVersion` sees 6; the field is additive.
- On VoXR's 699-row corpus nothing changes: 0 rows differ in replays or prefix verdicts with the switch on, and switch off is byte-identical.

**How it was proven.**
- **Tests.** The full Unity run is green: EditMode 255/255, PlayMode 934/934 (A1-A7, A10, A15, A16 by its diff).
- **Fuzz** (A8, A9, A11). On seeds 7 and 11, 120,000 utterances each, every must-be-0 count is 0: the invariant, trigger skips, whole-extraction mismatches, lean-count disagreements and eager violations.
- **Corpus.** A11's diff, A12 and A13 are all 0.
- **Audio benches** (A14). Both runs: no regression, no b flips in any of the 14 blocks, and 0 false fires in both arms.
- **DocCheck.** 66/66 (A17).
- **A18.** Release `--bench`, minimum of 3 interleaved runs per configuration (other sessions' load moved single runs by up to 2x).
  - **Corpus**, µs per utterance:
    - main: 21.8 switch on, 18.2 off
    - this branch: 35.3 switch on, 18.5 off
  - **FUZZ 7's first 2,000 utterances** (the bench's fixed 2,200 repetitions make all 120,000 take hours):
    - main: 27.7 on, 22.3 off
    - this branch: 39.8 on, 22.3 off
  - **Bytes per utterance:**
    - corpus: 488 everywhere except this branch with the switch on, 547
    - fuzz: 552 for main on and 656 for this branch on
  - **Sound-alike reference:** main 17.2, off 19.0, on 22.3.
  - **Poll path:** the zero-allocation poll-path tests stay green.
- **Reviews.** The independent review found two blocking issues, a hold gap for slot-led starts and an A4 test that proved a rescue. Both were fixed and the re-review approved. The A19 docs judge returned MET.
- **Full check.** Run on the pull request's head.

## Follow-ups

- None.
