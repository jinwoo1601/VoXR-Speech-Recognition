---
type: system
topic: r5-recorder
status: locked
locked: '2026-12-10, the human: "lock it"'
updated: 2026-12-10
sources:
  - Planning~/research/2026-09-05-next-level/03-critique-and-ranking.md:179 (the R5 row) and :230 (item 5, the cheapest experiment)
  - Planning~/research/2026-09-05-next-level/05-rulings.md:9-11 (ruling 1) and :100 (ruling 10)
  - Planning~/research/2026-09-05-next-level/research/R6-evaluation-methodology.md (Tier 1, 1a human-core)
  - 'G0, 2026-12-10, the human (memory~/items/r5-recorder.md and the trail): "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open"'
  - decisions/adr-0015-private-store.md
  - decisions/adr-0016-native-tap.md
  - decisions/adr-0017-pilot-quiet-only.md
  - decisions/adr-0018-pinned-detector-speech-bounds.md
---

# R5 recorder design

This is the recorder and the corpus manifest for R5 human-core, built ahead of the human's pilot. R5 is the human corpus of 10 speakers × 30 phrases × 3 conditions on Quest, half sealed (`Planning~/research/2026-09-05-next-level/03-critique-and-ranking.md:179`; method in `Planning~/research/2026-09-05-next-level/research/R6-evaluation-methodology.md`, Tier 1, 1a). Ruling 1 committed the campaign and set its first step, "a pilot of two speakers × the existing 16 phrases, to see whether the pass rate moves, while the recorder scene is built", and split the work: "The recorder scene + manifest is delegable engineering; the sessions are human-only" (`Planning~/research/2026-09-05-next-level/05-rulings.md:9-11`). The one constraint that shapes everything else: each take must be the device's own capture, 48 kHz mono pre-DSP, replayable unchanged through the push-mode harness, the audio bench and the joined rig. Nothing the speaker does may depend on what the recogniser heard.

> **What's decided.** A dormant internal tap at the bridge's ring buffer (adr-0016); an on-device recorder scene that prompts phrases and records each take with a fixed lead and tail, written as a 48 kHz mono 16-bit PCM WAV plus a per-session take log; a desktop assembler that turns pulled sessions into a corpus manifest in the fixture manifest's shape plus speaker, session, condition and take keys, with speech bounds from a pinned detector (adr-0018) and the seal set per speaker at enrollment; audio and manifest kept in a private store (adr-0015); the pilot is 2 speakers × 16 phrases, quiet (adr-0017). A number is provisional unless a source outside the project sets it.

## The model

The system tracks speakers, sessions, prompts and takes. Each take is kept with its status and, when redone, its reason; none is ever deleted. A session resolves into a folder of take files and one take log; the assembler resolves a store of sessions into one corpus manifest.

### Units

- **Speaker.** A pseudonymous id (S01, S02, ...). Each speaker's split, dev or sealed, is set at enrollment before their first take.
- **Session.** One speaker, one condition, one sitting.
- **Prompt list.** A data file of prompts: id, display text, segments for the split prompt, and expected intent, slots and transcript. The pilot's list is the 16 fixture cases in `Tests~/Fixtures/audio/manifest.json` (clean 8, homophone 2, slot-variant 3, filler 1, split 1, silence 1; `Planning~/design-docs/joined-rig.md:77`), each keyed by the TTS case's file stem so human and TTS pair on identical text. The campaign's 30 come later.
- **Take.** One attempt at one prompt in one session.
- **Chosen take.** The newest take with status ok for each (speaker, condition, prompt).

### Session flow

- **Enrollment.** The operator enters the speaker id and the condition, and the recorder checks liveness: the tap is armed and the input level is moving. It is a liveness check only; AAudio's silence on Quest 3 is the precedent (`Documentation~/native-bridge.md:186-190`).
- **Order.** Prompts come in a per-speaker seeded random order, and the seed is logged.
- **A take.** Arm the tap; capture at least 0.5 s of lead before the speak cue (provisional; longer than the TTS's 0.3 s lead, `Tests~/Fixtures/generate.py:34`, so an early start is still caught); the speaker speaks and presses done; capture a 1.0 s tail after the press (provisional; as the TTS tail does, `generate.py:35`, so the endpointer can finalise on replay); stop.
- **The split prompt.** It shows two lines with a pause cue between them and enforces no gap.
- **The silence prompt.** A fixed 3.0 s "stay silent" take (provisional; as long as the TTS silence case, `generate.py:38`). It records real room tone.

### Retakes and selection

- A take may be redone only for a reason from a fixed list: misread, cough or noise, spoke before the cue, interrupted.
- Every take is kept with its status and reason; none is deleted.
- The recogniser's output is never shown during a session.

### Live decode

During each take the bridge runs its normal capture session with the harness's pinned grammar, and the take log records each final transcript, hidden from the speaker. Afterwards the same take, replayed through the desktop harness, is compared with that transcript. That is a device-to-desktop agreement report, the device's arm64 libvosk build against the desktop's win64 0.3.45; it is reported and never a gate.

### Take files and the log

- **Where.** Takes are written on the device under the app's persistent data path, one folder per session, and pulled by the human over adb.
- **Format.** 48 kHz mono 16-bit PCM WAV, which the harness, the bench and the rig read today (`NativeBridge~/harness/wav_reader.h:2-4`). The device captures 48 kHz mono float (`NativeBridge~/src/audio_capture_audiorecord.cpp:67-85`); quantisation to 16 bits sits at about -96 dBFS, far below a headset mic's noise floor. Samples beyond ±1.0 are clamped and counted per take.
- **The session log header.** Device model, OS build, package version, capture parameters, grammar hash, recorder version, speaker id, condition, prompt-list hash and order seed.
- **One record per take.** Prompt id, take number, status and reason, file, sample count, clipped-sample count, tap and ring overflow flags, the cue's sample index, the done press's sample index, and the live finals.
- **Game audio.** For the game-audio condition the record also holds the playback clip's id, start sample and volume, so a later echo-cancellation study can align the audio.

### The assembler

- A desktop script in the public repo beside the fixture generator, run on the private store's path.
- It checks every take file (format, length against the log, SHA-256) and refuses a store whose file list or hashes disagree.
- It picks the chosen takes and marks speech bounds (adr-0018).
- It writes the corpus manifest. Top level: provenance (human, Quest, pilot or campaign, recording dates) and the detector's name and parameters. Per case: the keys the rig reads today (file, category inherited from the paired TTS case, phrase or segments, peak, expectedIntent, expectedSlots, expectedTranscript, description, speech bounds as sample ranges in the `speech` key, sealed, and layer = recogniser for the split prompt as in the TTS corpus), plus the new keys speaker, session, condition and take.
- The rig's case keys are a closed set (`Planning~/features/coverage-in-selection/ab-rig/JoinedInput.cs:136-152`, with `speech` read at `:559`), so it must grow by those four keys; that is a rig change.
- The manifest is regenerated by the assembler, never hand-edited, in the spirit of rulings 2 and 10's "re-pin, never edit" (`05-rulings.md:19`, `:102`).

### Sealing

- The split is per speaker and fixed at enrollment from a seeded assignment list, written to the store before the first campaign session, so no one picks a speaker's side after hearing them.
- The campaign is 5 dev and 5 sealed speakers (R6 1a).
- Pilot speakers are dev, because the pilot is looked at: it is ruling 10's human check for R14+R15 (`05-rulings.md:100`). A pilot speaker who records again in the campaign stays dev.
- The recorder and the assembler score nothing. Only the joined rig under `--evaluate` reads sealed cases (`Planning~/design-docs/joined-rig.md` rule 9; joined-rig adr-0005).

### Conditions

- **Quiet.**
- **Game audio.** The recorder loops a supplied clip through the headset speakers at a logged volume; the clip is the human's title audio.
- **Post-exertion.** A label only; the operator runs the exertion protocol before the session.
- The pilot is quiet only (adr-0017).

### Where it runs

- Quest only. The Editor's capture is Unity's Microphone (`Runtime/EditorMicBackend.cs`), a different path, so Editor runs are never corpus takes.
- The recorder's sources live in the package repo in a folder Unity does not import (a "~" folder), with their own assembly granted internal access, and are copied into the host project for a device build, as `Planning~/host-run/host_run.py` copies Tests~ for test runs.
- Building the scene, the device build and the sessions need the Unity Editor and the Quest, so they are the human's. The build stops before any step that needs the Editor (the G0 words).

## The decisions it puts to whoever drives it

- **Whether to retake.** The operator decides, bounded by the fixed reasons. The cost is session time against a cleaner take. The live result is hidden, so the choice cannot follow recognition.
- **When a session is done.** The operator decides. A short session leaves prompts without an ok take; the assembler reports them as missing and never fills them.
- **The game-audio volume.** The operator sets it. Louder is harder; it is logged, so it is comparable later.
- **Not the operator's.** The speaker's split is pre-registered, not chosen. Spending the holdout is the joined rig's decision, not this system's.

## Dynamics and failure modes

The rules produce a corpus in which every take is the device's own capture, every attempt is on record, and each (speaker, condition, prompt) resolves to one chosen take or a reported gap. The ways it could go wrong, each with the rule that stops it:

- **Selection by recognition.** Retaking until the recogniser hears the phrase would make the corpus measure only what already works. Stopped by: the live result is hidden, retake reasons are fixed, and every take is kept.
- **Holdout leakage.** Stopped by: a per-speaker pre-registered split, the sealed mark, and the rig's refusal of sealed cases without `--evaluate`.
- **Order and fatigue effects confounded with the phrase.** Stopped by: a seeded random order per speaker.
- **A clipped onset (speaking before the cue).** Stopped by: the lead window before the cue, the cue's sample index in the log, and the detector's flag.
- **A dead or silent mic.** Stopped by: the liveness check at enrollment, plus a per-take flag when the take's level stays at the floor.
- **Overflow gaps.** Stopped by: a take with a tap or ring overflow is invalid and marked so (adr-0016).
- **Device-to-desktop divergence.** Exposed by: the agreement report.
- **Store drift (a file lost or edited).** Stopped by: the SHA-256 list; the assembler refuses the store.
- **The detector threshold becoming a tuning knob.** Stopped by: the threshold is pinned once and recorded, and any change regenerates every bound as a recorded change (adr-0018).
- **Small n.** The pilot's 32 takes answer only whether the pass rate moved (`03-critique-and-ranking.md:230`), never a ranking: R6 Tier 3 needs at least 6 discordant flips in one direction for a result.

## Boundaries

- **Owns.** The tap; the recorder scene and its take log; the prompt-list format; the assembler; the corpus manifest's added keys; speech bounds on human takes; the mechanics of the speaker split.
- **Takes.** The capture backend, the front end and the decoder, all unchanged; the fixture manifest's shape and the 16 phrases' expectations; the rig's sealed and layer handling (joined-rig rules 9 and 11, adr-0005).
- **Hands off.** The sessions, speaker recruitment, the consent form, adb pulls, device builds and the on-device tap check go to the human (hold-list in `CLAUDE.md`). The 14 campaign phrases go to the campaign's requirements. The title audio goes to the human. Scoring and spending the holdout go to the joined rig. Latency use of the bounds goes to the audio bench. Negatives go to R4.
- **Does not decide.** The consent text; which speaker attributes are collected; the private store's medium.

## What it delivers

The pilot's 32 takes (2 × 16, quiet), replayable through the harness, the bench and the rig and paired with the 16 TTS cases on identical text. They answer critique item 5's question, whether the existing pass rate moves on human voices (`03-critique-and-ranking.md:230`). That gives ruling 10 its human check for R14+R15, and the same tool scales to the campaign's 900 takes with half sealed. It is the first human audio the project keeps: the 73-utterance field set kept none (R6, "The 73-utterance field set").

## Status and open items

- The consent form text and which speaker attributes are collected. Owner: the human.
- The private store's medium and path. Owner: the human, to be named before the requirements lock.
- The 14 campaign phrases. Owner: the campaign's requirements.
- The title audio for the game-audio condition. Owner: the human.
- The exertion protocol. Owner: the campaign.
- The rig's key set growing by speaker, session, condition and take, plus a blockwise bootstrap by speaker. Owner: the build, under joined-rig's ownership of the marks.
- The device build, the on-device tap check and the sessions. Owner: the human (hold-list).
- The stop before any Unity Editor step. Standing, from the G0 words: "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open".
- Forks: adr-0015, adr-0016, adr-0017 and adr-0018, all accepted 2026-12-10.
- Design status: locked at G1 on 2026-12-10, the human: "lock it".

## Backlog

| Name | Scope | Kind | Depends on |
|---|---|---|---|
| `r5-tap` | The dormant internal tap at the ring buffer's producer side (adr-0016): its internal exports and managed binding, the tap and ring overflow flags, and a push-mode desktop test that the tap's output equals the pushed input byte for byte; the arm64 .so rebuild, with the on-device check on the hold-list. | development | none |
| `r5-assembler` | The prompt-list format with the pilot's 16 prompts; the desktop assembler: file and hash checks, chosen takes, the pinned detector and its review flags (adr-0018), and the corpus manifest with the speaker, session, condition and take keys; the joined rig's key set grown by those four; the device-to-desktop agreement report. | development | none |
| `r5-recorder-scene` | The on-device recorder scene and its take log, in a folder Unity does not import, copied into the host for a device build: enrollment and liveness, the seeded order, takes with lead and tail, the fixed retake reasons, the hidden live decode, the three conditions, and the seeded speaker-split list. The device build, the on-device check and the sessions are the human's. | development | `r5-tap`, `r5-assembler` |
