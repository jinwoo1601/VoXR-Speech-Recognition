# r17-partial-words: landing note

**Why.** adr-0009 kills R17 on the gated wrong-fire rate, but the bridge's partials carried text only, so r17-rescore's re-score ran with the confidence gate bypassed. This work gives partials vosk's per-word confidences behind an internal switch and reruns the truth re-score gated, so the human can give the kill-or-keep verdict and choose T.

**What changed.**
- **Bridge.** `vosk_bridge_set_partial_words` is internal and off by default. Partials are now deduped on their `partial` text. A paired timer, for the bench only, runs each partial call with words off and on over the same decoder state. The arm64 `libvosk-bridge.so` is rebuilt; its timer reads `clock_gettime` because the Android link has no libc++ clock.
- **Harness.** `--partial-words`.
- **Editor mic backend.** An internal `PartialWords` switch, the same text-keyed dedupe, and 7 PlayMode tests.
- **Bench.** `--partial-words` (with `--partial-probe`) judges every partial both gated and ungated, side by side, and adds a host-only decoder-cost section.
- **Planning.** findings.md, and the check scripts that print its figures.

**Scope.** No public or inspector surface. Parser, API docs and `expectations.json` are untouched. With the switch off, every path behaves as on main (A1, byte-equal reports).

**Trade-offs.** The human's ruling (option 1) gates the words-on stream as vosk delivers it. That stream lags the words-off one: 42 non-empty partials against 229 on the clean set. In every one of the 150 rate rows, the gated cell equals the ungated cell. 111 of those cells have no would-be fire. No gated denominator exceeds 3 clips, so no group resolves 1 %. findings.md states this and rules nothing; the verdict and T are the human's. The gated runs pay for the paired timer's extra words-off call.

**What it could break.** With the switch off, nothing: the A1 reports are byte-equal, the 52-clip Editor replay matches, and the harness is at 52/52. On device, the rebuilt `.so` names the same libraries as before. A17 is the check.

**How it was proven.**
- **A1.** base `report.md` and `partial-probe.md` `cmp`-equal with main's, with `- Staged from:` dropped; no `partial_result` in the base dump.
- **A2 and A3.** 42 partials checked, 0 failures. 51 of 52 clips differ, 229 non-empty partials off and 42 on, finals 0 differences.
- **A4.** Harness 52/52 off and on; `expectations.json` untouched.
- **A5.** PlayMode 804/804, the 7 new tests among them.
- **A6 and A18.** partial-check 29/29, metrics 87/87, condition 39/39, voice 53/53, DocCheck 66/66.
- **A7-A10.** The four gated runs, each exit 0.
- **A11.** 630 of 630 cells, 0 mismatches.
- **A12-A14.** The greps.
- **A15.** No public surface added.
- **A16.** arm64 build exit 0; the switch's export is in the `.so`.
- **A19.** The independent judge: PASS.
- **Review.** The independent review: ACCEPT.
- **Full check.** Green.
- **A17.** Passed by the human on the Quest 3, 2026-12-04: mic capture, doff and the Meta menu each resumed, no new bridge error in logcat.

**Look-list.** `.scratch/r17-partial-words/clean/partial-probe.md` (gated beside ungated, decoder cost); findings.md's "What the gated runs show" and "Resolution".

## Follow-ups
- `vosk_bridge_set_partial_words` and `vosk_bridge_set_partial_timing` (`NativeBridge~/src/vosk_bridge.cpp:512`) pass a null `g_recognizer` to libvosk, and crash, when called after a failed `vosk_bridge_set_grammar` has left the bridge initialised without a recognizer.
- `VoxrSpeechRecogniser.DispatchJsonResult` (`Runtime/VoxrSpeechRecogniser.cs:653`) treats any JSON containing the string `"error"` as an error, so a result whose words include the word "error" is misread. This happens for finals today, and for every words-on partial once r17-runtime turns the switch on.
