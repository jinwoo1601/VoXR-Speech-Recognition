# Landing note - doubled-digits

**Why.** With a NumberSequence slot, a digit said twice was dropped or misread. On a Quest in The Long Burn, "intercept track one two eight eight" came back as "one two eight". VOSK estimates a bigram model from the grammar's entries, and no entry held a digit followed by itself.

**What changed.** `CollectGrammarEntries` (`Runtime/Commands/VoxrCommandParser.cs`) adds the ten phrases "zero zero" to "nine nine" whenever a NumberSequence slot exists, and none without one. This is the goal's patch as written. Three tests cover it. Two parser tests check the phrases are present with the slot and absent without it. One sound-alike test checks the live pair set is the same with and without the phrases. `command-sets.md`, `command-recognition.md` and the changelog's `[Unreleased]` / `Fixed` describe the change.

**Scope.** Managed code only. No public API change and no native rebuild. `NativeBridge~/harness/expectations.json` is not re-pinned; that waits on the human (see `blocked.md`).

**Trade-offs.** Ten entries, not all hundred digit pairs. The Long Burn's probe on synthetic TTS audio measured the hundred pairs worse (29/32 against 31/32 on the four failing tracks). That figure is the probe's and was not re-measured here. It is synthetic speech, not a human voice.

**What it could break.** Nothing in the package that the build found. The grammar validator, the vocabulary check and the sound-alike table each handle a two-word entry, and every word in the phrases is already an entry. The A/B rig's grammar guards compare the generated grammar with the harness pin, so the rig's bench and joined modes stop with exit 2 until the pin follows (inferred from `ab-rig/Joined.cs:443`, not run).

**How it was proven.** The full check was green on the head: EditMode 255/255, PlayMode 937/937, samples green, meta-check PASS. The three new tests each passed. An independent reviewer, briefed from the goal and the diff, gave ACCEPT with no blocking findings.

**Look-list.** On a Quest, say "one two eight eight" into a NumberSequence slot (the Human check; not done).

## Follow-ups

- None.
