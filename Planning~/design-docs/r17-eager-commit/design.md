---
type: system
topic: r17-eager-commit
status: locked
locked: '2026-12-04, "Lock it"'
updated: 2026-12-04
sources:
  - 'memory~/items/r17-eager-commit.md (the human''s G0 ruling, 2026-12-04: "Explain further", then "Agreed")'
  - Planning~/features/r17-partial-probe/findings.md
  - Planning~/research/2026-09-05-next-level/03-critique-and-ranking.md (R17 :191, rank 9 :238)
  - Planning~/research/2026-09-05-next-level/05-rulings.md (ruling 8 :73-75; shortlist item 9)
  - Planning~/research/2026-09-05-next-level/ideas/I3-latency-ux-redesign.md (P1 :47-72)
  - Planning~/design-docs/audio-bench/decisions/adr-0008-report-and-stop.md
  - Planning~/design-docs/r17-eager-commit/recon/2026-12-04-vosk-partial-words.md
  - Planning~/design-docs/r17-eager-commit/decisions/adr-0009-kill-every-group-gated.md
---

# R17 eager commit on partials design

R17 fires a command from a partial result (the decoder's in-progress hypothesis) instead of waiting for the final. The goal: it is the only change that removes both dominant timers, the endpointer's trailing silence and the buffer window, and the only one that can reach the 200–300 ms target (03-critique :238; ruled into the plan as item 9, ruling 8 at 05-rulings :73-75). Today nothing fires on a partial: partials only mark speech in progress so the buffer waits for its final (issue #207, PR #213). The shaping constraint: a fire cannot be undone. Retraction (R37) is closed for the cycle (ruling 8), so an early commit on a hypothesis the speaker did not say is a phantom command. A second, non-negotiable kill: any double fire under the commit watermark (03-critique :238).

> **What's decided.** (a) The kill metric is the wrong-fire rate, judged against the truth (what the speaker said), not against the final; rescues are reported beside it and never counted against R17; that is the human's G0 ruling of 2026-12-04, "Agreed". (b) The kill reads on the gated rerun, with every group deciding (adr-0009). (c) The mechanism: the parser's existing eager-commit verdict, unchanged, is run on word-carrying partials, behind a stability hold and the confidence gate, with a time watermark against double fires. (d) Three phases, with the human's verdict between phases 2 and 3. (e) The feature is opt-in, off by default. A number is provisional unless a source outside the project sets it.

## The model

### State

The utterance buffer, as today: the finals so far, with their token-aligned word confidences.

The current decoder segment's latest partial, as words, each with text, start, end and confidence.

The candidate: the command, intent plus slot values, that the last judged partial would commit, and when it was first judged.

The watermark: an audio time, the end of the last word of the span the last early fire consumed. It is held per decoder segment and cleared once that segment's final has been taken in.

### One step per partial

1. A partial arrives. If the feature is off, a command is pending (confirm or follow-up stays on the timer path, as the finals' eager path already does), or the partial carries no words, only the existing speech-in-progress mark applies (#207, unchanged).
2. The judged text is the buffer's text followed by the partial's words that start at or after the watermark. Words starting before it were already consumed. Confidences are aligned the same way, from the partial's own per-word confidence.
3. The parser's existing eager-commit verdict is asked of the judged text, unchanged, all seven conditions with it. Condition 7, the minConfidence gate, now runs, because the partial carries real confidences. vosk 0.3.45 computes a partial word's conf by the same MBR call as the final's, on the in-progress lattice, unscaled and unrescored, so a word's partial conf can differ from its final conf (recon §2).
4. Stability hold. A Commit only makes a candidate. The candidate fires when no partial changing it has arrived for T after it was first judged. The hold runs on the recogniser's own clock, since a stable partial produces no further event, so the hold's expiry is checked on time, not on the next partial. The consecutive-partials form (k≥2) is not used: on the probe's corpus k≥2 almost never fires, because the bridge emits a partial only when its text changes, and the next changed partial rarely commits the same command (findings, "Why k=2 and k=3 almost never fire"). T's candidates are 0 (equal to the probe's k=1), 100 and 200 ms, the probe's settings. The human chooses T at the verdict. It is provisional.
5. If the segment's final arrives before the hold expires, the candidate is dropped and the final takes the existing path, the finals' eager flush included. There is no fire from the partial.
6. The fire goes through the recogniser's ordinary flush path on the judged text, so every flush-side rule applies as for a final: the leading-required-miss bar, the cooldown, pending entry and the diagnostics. The buffer is consumed as a flush consumes it today. The watermark is set to the end time of the last judged word.
7. Later partials of the same segment are judged on their words after the watermark only (rule 2). When the segment's final arrives, its words starting before the watermark are dropped, and the rest are appended to the buffer as an ordinary final. The watermark then clears.
8. If the dropped part of that final, read alone, names a different command from the one fired, that is a contradiction. It is recorded in the session log and the match diagnostics. Nothing else fires, and no retraction event exists (R37 closed).

### Why a time watermark, not a token count

I3-P1 proposed the count (I3 :54).

A final can revise the committed words ("enable all" was committed, and the final read "enable", findings table), so a token count strips the wrong words, while word times survive a text revision.

Partial and final word times use the same formula and time base within vosk (recon §3).

How that base advances across segments was not read (recon §3, UNVERIFIED), so the watermark is held per segment and never compared across one.

## The decisions it puts to whoever drives it

### The integrating developer

Turning it on: one opt-in, which requires the existing complete-match eager flush setting, itself off by default. It buys the fire on the stable partial: on TTS, p50 gains of +0.31 s to +0.94 s over the agreeing clips, across the groups at k=1, T=100 ms and T=200 ms (findings, gain tables), provisional and not proven (adr-0008). It costs exposure to a revised hypothesis that cannot be undone, plus the per-partial decoder cost below.

T: a longer hold lowers the chance of firing on a hypothesis about to be revised but gives back latency one-for-one. In the probe, T=200 ms held back both s1.0-snr5 clips that T=100 ms fired on, but those two were rescues, and it still did not stop the 'disengage' wrong fire, whose next partial came more than 200 ms later. No value dominates.

### The maintainer

At the verdict after phase 2: kill or keep, by the rule in adr-0009, and which T.

Off by default is not a choice put to anyone this cycle: a TTS number can stop a change but never prove one (adr-0008), so default-on waits for human audio (R5).

## Dynamics and failure modes

On a command the verdict already calls complete, unextendable and confident, the fire moves from after the endpointer plus the buffer window to the stable partial.

Everything else waits for the final exactly as today.

Failure modes, each with its stopping rule:

- Double fire: the final re-delivers the committed words. Stopped by the watermark (rules 6–7). Any double fire in the watermark tests kills R17.
- Wrong fire on a hypothesis later revised (the probe's 'disengage' → cease_fire() at s0.9-snr5). Stopped by the confidence gate and the hold. Measured by the wrong-fire rate, the kill (adr-0009).
- Stranded tail: a second command in the same segment after the committed one. Kept, because words starting at or after the watermark are judged and buffered.
- Split command: the buffer is consumed on a half-spoken command. The verdict already refuses incomplete, extendable, tail-missing and leading-missed spans, inherited unchanged.
- Dead zone: a hold longer than the segment's tail makes the final always arrive first, so the feature is inert but harmless (rule 5).
- Rescue: an early commit fires the right command where the final would have missed (three of the probe's four contradictions). This is a gain, reported beside the rate, never against it.
- Decoder cost: with partial words on, every partial runs lattice word alignment and an MBR pass, not a best-path read, with no caching found. The cost is unmeasured and likely grows with utterance length (recon §4). It is a risk on Quest. It is reported by the bench in phase 2 and read on the device by the human check.

## The phases

- Phase 1: re-score the probe's existing partial logs against the truth. Per group, never pooled: wrong fires, rescues, gains, at each probe setting. Ungated. It is reported, and it does not kill (adr-0009).
- Phase 2: turn on partial words in both delivery paths, behind a switch that is off by default. Carry the words and their confidences to the probe. Rerun the probe gated, on the four runs (clean, the grid at seed 7, the 12 voices, paced) per group, with the per-partial decoder cost. Then the human's verdict: kill if any group's gated wrong-fire rate is above ~1 %, otherwise the human picks T.
- Phase 3, only if R17 survives: the runtime path of the model above, with the watermark tests as the second kill.

## Boundaries

Owns: the partial-side judging, the stability hold, the watermark and the early fire's route.

Takes: the parser's eager-commit verdict and the recogniser's flush path, both unchanged (no parser change).

Takes: word-carrying partials from both delivery paths, the native bridge and the Editor mic backend, each of which calls vosk directly.

Takes: the bench (audio-bench, the joined rig and its partial probe) for every measurement.

Takes: the clips' truth labels from the bench's generator speech truth (audio-bench adr-0006).

Hands off: the wrong-fire rate, as the evidence any future R37 reopening must cite (ruling 8).

Does not decide: retraction (R37, closed); default-on (waits for R5); N-best and parse agreement (R12); any change to the public partial-text event.

Words travel to the command layer by a route the build chooses, without removing or changing that event.

Partial words stay off in the bridge unless the opt-in asks for them, so a consumer who leaves R17 off pays no decoder cost.

Hold-list: the native-bridge change is on the project's hold-list. Its Quest check (mic capture, OnApplicationPause, the bridge) is the human's and is reported deferred, never claimed.

## What it delivers

The mechanism above removes both dominant timers on the commands the verdict already trusts.

The probe's TTS gains are listed above.

The goal's 200–300 ms target (03-critique :238) is not shown by TTS and waits for R5.

## Status and open items

- adr-0009: the kill reads on the gated rerun, every group deciding. Accepted 2026-12-04.
- T: the human's, at the verdict after phase 2.
- Time base across segments (recon §3, UNVERIFIED): the build confirms partial and final word times line up within a segment. The watermark never crosses one.
- Per-partial decoder cost on Quest (recon §4): the human check.
- Resolution: groups hold 7–36 clips with a would-be fire, and at most 15 phrases, so 0/n cannot resolve 1 % (findings, Resolution). A surviving R17 is unproven until R5.
- Forward: R37's reopening cites this rate (ruling 8).

## Backlog

Each row is locked and landed on its own. r17-runtime opens only if the human's verdict at the end of r17-partial-words keeps R17.

| Name | Scope | Kind | Depends on |
|---|---|---|---|
| r17-rescore | Phase 1: re-score the probe's existing partial logs against the truth, per group, never pooled: wrong fires, rescues and gains at each probe setting; ungated, reported, never kills (adr-0009) | development | none |
| r17-partial-words | Phase 2: partial words in the native bridge and the Editor mic path behind a switch off by default; words and confidences carried to the probe; the gated rerun on the four runs per group, with the per-partial decoder cost; ends at the human's verdict and T | development | r17-rescore |
| r17-runtime | Phase 3, only on a keep verdict: the opt-in runtime path (stability hold, time watermark, early fire through the flush path), with the watermark tests as the second kill | development | r17-partial-words |
