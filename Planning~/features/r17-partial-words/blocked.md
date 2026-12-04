# BLOCKED: r17-partial-words, 2026-12-04

*Resolved 2026-12-04T13:11Z: the human passed A17 on the Quest; the trail's ruling row holds the words. The build went on to the landing.*

## Now, 2026-12-04T09:25Z: ready but for A17

Every criterion but A17 is proven on this branch. The trail's rows from 08:33Z on hold the commands and outputs; landing.md and findings.md summarise them. The independent review gave REVIEW VERDICT: ACCEPT, and the A19 judge gave A19 VERDICT: PASS. The full check is green.

**A17, held: the Quest Human check.** Build the host `D:\Workspace\VoXR TestGround` to the Quest from this tree, with the switch at its default (off). Check that:
- mic capture recognises commands;
- OnApplicationPause, on doff and on the system menu, behaves as on main;
- logcat shows no new bridge error.

The shipped `Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so` is rebuilt in this branch. Its partial dedupe now keys on the `partial` text, and its timer reads `clock_gettime`. It links the same libraries as before (libc, libdl, liblog, libm, libvosk).

On the human's verdict, the build records it as a `ruling` row, opens the PR, proves its head with the full check, and reports FINISHED. A failure goes back to the human.

The R17 verdict (kill or keep) and T are separate. They are the human's, on findings.md, and do not hold the landing (trail, 2026-12-04T07:16Z).

---

*Ruled 2026-12-04T08:10Z: the human chose option 1 ("1"). The text below is the write-up as it stood at the stop.*

## Why the build stopped

The locked requirements assume that partial words leave a partial's text alone. §2 In 4 says per-word times and confs "would change that JSON on every decode", so deduping on the text keeps "the sequence of delivered partial texts" the same with the switch on as off. A2, A3 and A11 rest on that. vosk 0.3.45 disproves it.

With partial words on, `vosk_recognizer_partial_result` builds its text from the MBR one-best of `decoder_->GetLattice(NumFramesInLattice(), false)` (recon §1). That lattice is the incremental determinizer's, and it lags the decoder. Words off, the text comes from `GetBestPath` over every decoded frame. On the same decoder state, the two texts mostly differ. So the switch changes the delivered partial stream itself, not only its JSON. This is a contradiction with locked text (contract term 5), so the requirements must be reopened by the human.

## Evidence

All on the 52 harness clips, host build of this branch (commit below), `vendor/overlaid/continuous-default`.

1. The delivered stream. These commands are run from `NativeBridge~/`: `./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default --fixtures "../Tests~/Fixtures/audio/tts" --manifest harness/expectations.json --dump ../.scratch/r17-partial-words/proto/off.jsonl`, and the same with `--partial-words` into `on.jsonl`. Then `python3 "Planning~/features/r17-partial-words/probe/streams.py" .scratch/r17-partial-words/proto/off.jsonl .scratch/r17-partial-words/proto/on.jsonl` prints `cases 52 differing 51`. Words off, 229 non-empty partials are delivered (the same script, off against off, prints `nonempty partials on 229`). Words on, 42 are delivered. Both runs exit 0, 52/52: the finals do not move.
2. Not the timer. A rerun with partial words on and the paired timer off gives the same dump as the timed run, `cases 52 differing 0` against `on.jsonl`.
3. The same decoder state, both ways. With `probe/pairs.patch` applied to the bridge (one stderr line per partial call: the words-off text, then the words-on text, from the paired timer's two calls), the `--partial-words` run's stderr goes to `pairs.txt`. Then `python3 "Planning~/features/r17-partial-words/probe/pairs.py" .scratch/r17-partial-words/proto/pairs.txt` prints these lines:
   - `calls 3682 off non-empty 1255 on equal 6 on empty 891 on other 358 of which on is a strict prefix of off 314`.
   - `off-delivered non-empty 229 on equal 0 on empty 179`.

   Examples: off `fire two torpedoes at bravo two`, on `fire two`; off `set heading two seven zero`, on `set heading two`.
4. The determinization delay. `bash "Planning~/features/r17-partial-words/probe/delay.sh"` (with the patch applied) appends `--determinize-max-delay` and `--determinize-min-chunk-size` to a copy of the model conf and reruns 3. At max delay 10 and min chunk 5: `off-delivered non-empty 229 on equal 64 on empty 42`. At 2 and 1: `on equal 2 on empty 92`. Both runs move one final: `ladder_p_set_heading_two_seven_zero_gap300ms.wav` hears `set heading to seven zero`, harness exit 1, 51/52.

## What is built, on the branch

- The bridge has `vosk_bridge_set_partial_words` (internal, off at init, kept across reset and grammar change, cleared by destroy). It dedupes partials on their `partial` text, not the whole JSON. Words off, that is the same rule as today.
- The bridge has a paired timer, `vosk_bridge_set_partial_timing` and `vosk_bridge_take_partial_timings`. Each partial call runs words off and words on on the same decoder state, alternating which goes first, and records both times.
- The harness has `--partial-words`. It turns both on and writes `partialWords` in the header and `partialOffNs` and `partialOnNs` per case.

Not started: the Editor mic backend, the bench flag and gated probe, the scripts, the runs, the arm64 `.so` and findings.md. Each depends on the ruling below.

## The choice

1. **Gate the words-on stream as delivered (recommended).** Reopen §2 In 4, A3 and A11. With the switch on, the bridge and the Editor backend deliver vosk's words-on partials, deduped on text. That is the stream a runtime with the gate would really see. The gated and ungated rows both come from that stream, so the gate's effect is read on equal terms. A3 becomes a reported comparison, per group: non-empty partials delivered off against on. A11 holds on the switch-off base run only. What it costs: the rates mix in the lag. Fewer, later partials fire less and gain less, and the page must say so beside the gated rate.
2. **Paired: words-off text, same-state words-on confs, aligned by token.** This keeps A3 and A11 as written. But 179 of the 229 delivered partials would carry no words. A token with no word bypasses the gate (`ComputeConfidence`), so the gated rate would sit near the ungated one and decide little. A runtime would also pay both decoder calls per partial.
3. **Lower the determinization delay in the model conf.** It closes part of the lag (64 of 229 at delay 10). But it changes the decode regime and moves a final, which needs a re-pin, and a re-pin is on the hold-list. Not recommended.
4. **Stop here.** R17's confidence gate cannot run on vosk 0.3.45's partials without changing the partial stream. The verdict is given on r17-rescore's ungated figures and this evidence. The branch's bridge work lands or is dropped on the human's word.

The build resumes on the human's ruling, quoted into the trail with phase `ruling`, and on the requirements re-locked where the ruling reopens them (rule 1).
