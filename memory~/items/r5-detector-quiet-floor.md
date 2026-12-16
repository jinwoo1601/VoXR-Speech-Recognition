---
slug: r5-detector-quiet-floor
kind: deferral
route: untriaged
status: open
checked: 2026-12-16
raised: 2026-12-16; the human in the main session after the R5 pilot, "Speech detector too sensitive file it."
title: R5 speech detector too sensitive: a -90 to -120 dBFS quiet-room floor flags half the pilot's takes
---

The R5 pilot's one session, S01-quiet-4 (`D:/Workspace/VoXR-R5-store`), assembled with 8 of 16 chosen takes flagged (`bursts`, and `before-cue` on 5 flags). The human listened to all 8: "they all sound fine to me. they have some slience before i start speaking. but sounds have no problem."

Why: the detector (adr-0018, parameters provisional: floorPercentile 20, thresholdDb 12, minGapMs 400, minBurstMs 100, marginDb 20, tuned on padded TTS with a -60 dBFS floor) takes its noise floor from the pre-cue frames, which on the Quest in a quiet room sit at -90 to -120 dBFS. A frame 12 dB above that is active, so breaths, clicks and room sounds at -40 to -70 dBFS, 30-50 dB under the speech (-17 to -40 dBFS), become extra bursts; on the split prompt the whole take from sample 0 joined into one burst.

The pilot's reviewed bounds (`review.json`) used frames at or above -50 dBFS with gaps under 400 ms joined; that gave every flagged take the prompt's burst count (1, or 2 for the split prompt).

Ways forward to weigh: a floor clamp (an absolute minimum floor such as -60 dBFS), a threshold relative to the take's peak as well as the floor, or retuning on the pilot's takes. A change is an edit to the pinned value in `Tests~/Fixtures/assemble.py`, which prints what moved; reviewed bounds stay.

Related: r5-assembler-follow-up-1 (the bench's truth rule refuses floor-relative human bounds).
