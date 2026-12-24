# Landing note - doubled-digits

**Why.** With a NumberSequence slot, a digit said twice was dropped or misread. On a Quest in The Long Burn, "intercept track one two eight eight" came back as "one two eight". VOSK estimates a bigram model from the grammar's entries, and no entry held a digit followed by itself.

**What changed.** `CollectGrammarEntries` (`Runtime/Commands/VoxrCommandParser.cs`) adds the ten phrases "zero zero" to "nine nine" whenever a NumberSequence slot exists, and none without one. This is the goal's patch as written. Three tests cover it. Two parser tests check the phrases are present with the slot and absent without it. One sound-alike test checks the live pair set is the same with and without the phrases. `command-sets.md`, `command-recognition.md` and the changelog describe the change. On the human's ruling ("Update the pin"), `NativeBridge~/harness/expectations.json` is re-pinned.

**The re-pin.** The A/B rig's `--grammar` staged from main equals the old pin's grammar (133 entries). Staged from this tree it is that grammar plus exactly the ten phrases (143). The pin's `grammar` is now that output, so the rig's grammar guard passes. `--write-baseline` under it moved one case. `ladder_p_orient_heading_one_eight_zero_gap600ms` now comes back as one final, "orient heading one eight zero", instead of "orient heading one" and "eight zero". The words are the same and only the split moved, so the README's review rule accepts it. `_comment`, `gain`, `libvosk`, `modelConf`, the other 51 cases and all front-end pins are unchanged.

**Scope.** Managed code, tests, docs and the harness pin. No public API change and no native rebuild.

**Trade-offs.** Ten entries, not all hundred digit pairs. The Long Burn's probe on synthetic TTS audio measured the hundred pairs worse (29/32 against 31/32 on the four failing tracks). That figure is the probe's and was not re-measured here. It is synthetic speech, not a human voice.

**What it could break.** The 0.6 s pause-ladder rung no longer splits on this grammar. The ladder is a bench corpus that Tier B skips (`VoxrWavReplayTests.cs:131`), so a bench that reads the split at that rung reads one band differently. Nothing in the package that the build found. The grammar validator, the vocabulary check and the sound-alike table each handle a two-word entry.

**How it was proven.** Full check: host_run EditMode 255/255 and PlayMode 937/937, samples green, meta-check PASS. The three new tests each passed. The desktop harness passes 52/52 against the old pin before the re-pin and 52/52 against the new pin after it, on this host. The full check's native-desktop gate stops on any change to the pin, by design, for the human's verdict, and that verdict is given. An independent reviewer, briefed from the goal and the diff, gave ACCEPT with no blocking findings.

**Look-list.** On a Quest, say "one two eight eight" into a NumberSequence slot (the Human check; not done).

## Follow-ups

- None.
