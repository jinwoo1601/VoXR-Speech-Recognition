---
id: adr-0018
title: A pinned energy detector with a person's review of flagged takes over decoder word times or hand-marking every take
status: accepted
date: 2026-12-10
topic: r5-recorder
---

# A pinned energy detector with a person's review of flagged takes over decoder word times or hand-marking every take

## The fork

How to mark speech start and end on human takes. The audio bench takes end of speech from the generator's truth, which exists only for TTS, and leaves "How to mark speech end on R5 human recordings" open (`Planning~/design-docs/audio-bench/decisions/adr-0006-generator-speech-truth.md`); the bench names its owner as the R5 corpus work (`Planning~/design-docs/audio-bench.md:207`). The corpus manifest carries speech bounds per case, so the assembler needs a way to set them.

## Options considered

- **(A) A pinned offline energy detector, with review.** A detector with a fixed, recorded threshold marks the bounds inside each take, and the takes it flags go to a person's review at annotation. It is deterministic, cheap and independent of the decoder.
- **(B) VOSK word times from a pinned reference decode.** It adds no new knob. It is circular: it biases any latency comparison between decoders or endpointers.
- **(C) Hand-mark every take in an audio editor.** It is the most accurate. It costs 900 marks at campaign scale.

## The decision

(A), a pinned detector plus review. The detector runs on 10 ms frames with a threshold set relative to the take's own pre-cue noise floor (both provisional). It flags a take when:

- the speech-to-floor margin is low;
- there are more bursts than the prompt expects (two for the split prompt, none for the silence prompt);
- speech starts before the cue;
- speech touches the end of the take.

The threshold and parameters are written into the manifest. A person's review may move a flagged bound, and the manifest records that the bound was reviewed.

## Why the rejected options lost

- **(B) Decoder word times.** It measures the decoder with the decoder, so it biases any latency comparison between decoders or endpointers. It never wins for latency.
- **(C) Hand-mark every take.** 900 marks at campaign scale. It would win at pilot scale alone.

## Consequences

- The threshold is a knob, as audio-bench adr-0006 warned of an energy detector, so it is pinned once and recorded in the manifest.
- Changing the threshold or parameters regenerates every bound and is a recorded change, never a hand edit.
- A reviewed bound is marked as reviewed in the manifest.
- Flagged takes need a person's review at annotation.
- The bench's open item on speech end for R5 human recordings is answered here.

## Status

Accepted on 2026-12-10 by the human's words, quoted: "Pinned detector + review (Recommended)".
