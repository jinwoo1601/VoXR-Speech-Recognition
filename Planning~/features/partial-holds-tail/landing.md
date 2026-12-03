# Landing note - partial-holds-tail

**Why.** Consumers who buffer speech in VoxrCommandRecogniser lost a tail the speaker had already started (issue #207). The prefix hold fired a held head alone while its tail was still being spoken, and a split order whose tail finalised after `bufferWindow` was dropped. The buffer was driven by finals alone, and partials were heard only in the Editor.

**What changed.**
- `UtteranceBuffer` tracks speech in progress: a non-empty partial after the last final, while the buffer holds one. `ShouldFlush` refuses until the next final (empty or not) or until `bufferWindow` after the last such partial. Appending, flushing and resetting clear it.
- `VoxrCommandRecogniser` subscribes `OnPartialResult` in every build. `HandlePartialResult` marks speech; only its `LastPartialResult` write stays Editor-only. Every final ends speech in progress.
- Rig: `RunWorld` takes an optional setup action; five `partial-*` drive-check worlds, each checked against a control with the partials removed.
- Tests: `PartialHoldsTests` (Play Mode, timed cases) and `PartialHoldsEditorTests` (Edit Mode, clockless edges).
- Docs: a "Speech in progress" subsection in command-recognition.md, the corrected prefix-hold claim, both API rows, a KNOWN_LIMITATIONS entry with a measured repro, editor-testing.md's injection note, and a CHANGELOG Fixed entry citing #207.

**Scope.** Fixed behaviour with no new field or public API, per the ruling. Nothing fires on partials. No change under NativeBridge~/ or the audio fixtures.

**Trade-offs.** Speech that starts inside the hold or window now joins the buffered command. A short held command followed by stray in-grammar words can fall under `minScore` ("set heading one hotel one target" scores 0.500). A held head followed by speech waits for that speech's final, at most `bufferWindow` after its last partial. If the joined buffer is not one complete command, it then waits a further full `bufferWindow`. An `[unk]` partial from a cough counts as speech. At the PC default `bufferWindow` of 0.5 the bound is short, so the fix saves fewer tails there than at Quest's 2.0 (the reviewer's inference, not measured).

**What it could break.** Games that relied on the hold firing a head in about `prefixHoldSeconds` while the player kept talking now wait longer. Non-empty partials from background talk or noise delay a flush until VOSK finalises that speech, or `bufferWindow` after the last of them. Each new partial restarts that bound, so a steady stream of them holds the buffer until its final.

**How it was proven.** A1-A6: the joined rig's drive-check, 10/10 worlds on the tree; against main's runtime the four behaviour worlds fail and silence passes. A7: `host_run` EditMode 3/3 and PlayMode 5/5, `result: green`; on main's runtime the held-tail and window-tail tests fail. A8: both bench A/Bs `verdict: no regression found`. The clean TTS fixtures carry no mid-command pause, so this gates regressions and does not exercise the fix. A9: the grep prints nothing; Samples~ compile `0 Error(s)`, with a canary proven red. A10: empty diff stat. A11 and the code verdict: an independent reviewer found no blocking code issue and two false doc claims, both overstating the wait; fixed in 6228d22 and re-reviewed. Its non-blocking notes: the Play Mode tests run on the real clock with about 0.15 s margins, so a frame stall over 0.2 s on a loaded host could fail one; the empty-buffer and zero-window tests pass on main by design (they pin today's behaviour); `UtteranceBufferTests` has no unit test of the new members. Full check: on the pull request's head.

Look-list: on the Quest headset, re-run the issue comment's head-tail gap table (0.36-0.99 s) on the landed tree (the Human check).

## Follow-ups

- None.
