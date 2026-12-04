---
type: recon
topic: r17-eager-commit
date: 2026-12-04
source: researcher, 2026-12-04, from the vosk-api v0.3.45 source as fetched (not cloned)
---

# Recon: vosk-api 0.3.45, what `set_partial_words` puts on a partial, 2026-12-04

Filed from the researcher's hand-back of 2026-12-04. The recon decides nothing. Every quote and line number comes from a fetch tool's reading of the raw v0.3.45 files, not from a clone. Line numbers are approximate (UNVERIFIED), and v0.3.45 was not compared against master.

Sources, all read 2026-12-04:

- S1: https://raw.githubusercontent.com/alphacep/vosk-api/v0.3.45/src/recognizer.cc
- S2: https://raw.githubusercontent.com/alphacep/vosk-api/v0.3.45/src/recognizer.h
- S3: https://raw.githubusercontent.com/alphacep/vosk-api/v0.3.45/src/vosk_api.h

Checked locally on 2026-12-04: the symbol `vosk_recognizer_set_partial_words` is present in both shipped binaries, `Runtime/Plugins/x86_64/libvosk.dll` and `Runtime/Plugins/Android/arm64-v8a/libvosk.so` (one `grep -c -a` hit each). It is declared at `NativeBridge~/include/vosk_api.h:31`.

## 1. What `vosk_recognizer_partial_result` returns with partial words on

When `partial_words_` is true, `Recognizer::PartialResult()` (S1, about lines 782-856) returns one of three shapes:

- If the recognizer is not running, `StoreEmptyReturn()`.
- If the lattice has no frames, `{"partial": ""}`, with no `partial_result` key.
- Otherwise:

```json
{
  "partial_result": [ {"word": "...", "start": 0.0, "end": 0.0, "conf": 0.0}, ... ],
  "partial": "word word ..."
}
```

The header (S3, about lines 249-259) documents only the `partial` field.

## 2. Per-word `conf`

It is a real MBR posterior, not a constant. The partial path builds `MinimumBayesRisk mbr(aligned_lat);` and sets `word["conf"] = conf[i]` from `mbr.GetOneBestConfidences()`. That is the same call the final's `MbrResult` uses (S1, about line 481).

The two differ in their lattice. The partial's lattice is in progress and non-final. The final's is scaled (`fst::ScaleLattice(fst::GraphLatticeScale(0.9), &rlat)`) and rescored with CARPA/RNNLM where present, and the partial's is neither. So the same word can carry a different `conf` on a partial than on the final.

## 3. Partial word times and their time base

The times come from `mbr.GetOneBestTimes()` on the word-aligned partial lattice. That lattice is `WordAlignLatticePartial` when `winfo_` exists, else `CopyLatticeForMbr`, over `decoder_->GetLattice(NumFramesInLattice(), false)`.

The formula is `samples_round_start_ / sample_frequency_ + (frame_offset_ + times[i].first) * 0.03`, in seconds. It is identical to the final's word-time expression (S1, about line 481 onward), so partial and final word times share one time base. How `samples_round_start_` and `frame_offset_` advance between utterances was not read (UNVERIFIED).

## 4. Extra compute per partial

There is extra compute on every partial. With partial words off, a partial is `GetBestPath` plus `GetLinearSymbolSequence`. With them on, every partial runs `GetLattice`, word alignment and a `MinimumBayesRisk` construction, with no caching found (S1, `PartialResult`). No benchmark was found, so the cost is NOT FOUND. The researcher's inference is that it grows with the lattice, so with utterance length.

## 5. Interactions

- `partial_words_` is read only in `PartialResult`. `max_alternatives_` and `words_` are read only on the final path, so neither suppresses the other (S1).
- The defaults are 0 / false / false (S2, about lines 100-102).
- The grammar-mode constructor leaves `partial_words_` at its default, and `PartialResult` has no grammar branch, so grammar recognizers take the same path. Runtime behaviour with grammars was not tested (UNVERIFIED).

## 6. The plain `"partial"` key

It is still present, as the space-joined text of the same words.
