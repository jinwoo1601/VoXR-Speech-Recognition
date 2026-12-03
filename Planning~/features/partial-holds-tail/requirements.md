---
type: requirements
work: partial-holds-tail
status: draft
locked: <set at G1: the date and the human's word, quoted>
sources:
  - GitHub issue #207, "Partial results never extend the utterance buffer or prefix hold, so a tail the speaker has already started is cut off" (body and its headset comment of 2026-12-03)
  - "the human's G0 words, 2026-12-03: \"Yes\"" (trail row 2026-12-03T21:40Z, items issue-207)
  - "the human's requirements ruling, 2026-12-03: \"Always on (Recommended)\"" (trail row 2026-12-03T21:51Z)
---

# partial-holds-tail requirements

## 1. Why

This is for consumers of VoxrCommandRecogniser who use the utterance buffer, most of all with eagerFlushOnCompleteMatch and prefixHoldSeconds. The Long Burn, a consumer game, found it. A command with an optional tail is armed for the prefix hold when its head's FINAL arrives. The tail's PARTIAL arrives inside the hold, but nothing reads it. So the head fires alone, and the tail's final lands afterwards and completes nothing. The same fault loses a whole order that waits the full bufferWindow. The window runs from the last final, so a tail already being spoken that finalises after the window is dropped.

Bench trace (issue): head final audio 3.072 "intercept track one two zero one"; partials 3.328 "ahead", 3.584 "hard"; fire at frame 3.689 intercept_target without the tail; tail final 4.267 "hard". Second case: `make range {range} clicks track {track}`, head scores 0.500 < minScore 0.6; head final 2.560, partial "track" 3.072, window (2 s) closes 4.560, tail final 4.779, nothing fires. Headset confirmation (Quest 3 over Link, 2026-12-03): every head–tail gap of 0.63 s or more split the order, and every gap of 0.36 s or less kept it. In the game, an intercept that loses "hard" is accepted at the default burn, and the spoken "hard" is dropped silently.

The root at main: `Runtime/Commands/VoxrCommandRecogniser.cs` subscribes OnPartialResult only under UNITY_EDITOR, and HandlePartialResult only stores LastPartialResult. The buffer is appended and its clock set only from finals (`UtteranceBuffer.Append`, `ShouldFlush`). Documentation~/command-recognition.md (Prefix hold section) claims a held match "fires ~0.6s after the speaker stops" and "the continuation lands well inside 0.6s". KNOWN_LIMITATIONS covers only a pause longer than bufferWindow, not a tail already being spoken.

The issue's expected behaviour, quoted: "Speech still in progress, meaning a non-empty partial that arrives after the buffer's last final, keeps the buffer open (or re-arms the hold) until its final arrives, on device as well as in the Editor." The human ruled it fixed behaviour, with no Inspector toggle: "Always on (Recommended)" (2026-12-03). What is protected when a tradeoff forces a cut: a tail the speaker has already started is never cut off, and the buffer still always flushes in bounded time.

## 2. Scope

- In:
  1. The rule. While the buffer holds at least one final, a non-empty partial (text not empty or whitespace) that arrives after the buffer's last final marks speech in progress. While speech is in progress the buffer does not flush on its timer, neither the full bufferWindow nor the prefix hold. Speech in progress ends with the next final, empty or not. A non-empty final is appended and re-evaluated as today (eager commit, hold, window). If no final follows, speech in progress ends bufferWindow after the last non-empty partial, and the buffer then flushes as it would have at its timer.
  2. It applies to every buffered path: the plain window, the eager prefix hold, and the timer path while a command is pending.
  3. Fixed behaviour, with no new serialized field or public API (the ruling). It holds in the Editor and in a player build alike: the partial subscription is no longer Editor-only. The Editor-only LastPartialResult diagnostic keeps working.
  4. Unchanged: bufferWindow 0 (no buffering; partials ignored); a partial while the buffer is empty starts nothing; empty partials (VOSK's silence partials) change nothing; FlushPendingBuffer (push-to-talk release) and OnDisable still flush at once; swapping or disabling the SpeechRecogniser unsubscribes the partial handler as it does the final handler.
  5. Docs with the work. command-recognition.md's Utterance Buffer and Prefix hold sections state the rule and its bound, and correct the "fires ~0.6s after the speaker stops" claim. KNOWN_LIMITATIONS gains the trade-off: speech that starts inside the hold or window now joins the held command; with coverage scoring, a short held command followed by a stray in-grammar word can fall below minScore where it used to fire alone; and a head followed by speech waits for that speech's final. CHANGELOG [Unreleased] gets an entry citing #207.
- Out:
  1. Committing or firing on partials (eager commit on partials, set_partial_words, stability gate). That is R17 in Planning~/research/2026-09-05-next-level/05-rulings.md, its own work.
  2. Endpointer profile defaults (c800592's Responsive). Not changed here; endpointer-profile's own.
  3. NativeBridge~/, Tests~/Fixtures/audio, NativeBridge~/harness/expectations.json. Untouched; a needed change there is a scope stop.
  4. On-device Quest confirmation of the fix. It is the project's Human check (hold-list) and goes on the look-list, not a criterion, since no criterion here needs the headset (the bridge is unchanged and partials already reach a player build).
  5. New bench audio cases with mid-command pauses. Later bench work.
- Depends on: none.

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `STAGE` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/pht/stage recogniser && (cd .scratch/pht/stage && dotnet build -v q --nologo && dotnet run --no-build -- --joined drive-check)`. It is the joined rig's drive-check, which compiles Runtime/ in the player shape (UNITY_EDITOR not defined) and drives VoxrSpeechRecogniser and VoxrCommandRecogniser on a staged frame clock. `AB` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench-ab.sh"`. `HOST` stands for `py "Planning~/host-run/host_run.py"`. New drive-check worlds and host tests the criteria name are the builder's to add; each world's or test's name begins with `partial`/`PartialHolds` as stated. Each criterion is proven at G2 on the tree that lands.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | A held tail is not cut off. With bufferWindow 2, eagerFlushOnCompleteMatch on, prefixHoldSeconds 0.6, and a command that is a complete-but-extendable head of a longer one: head final at t, a non-empty partial at t+0.26, another at t+0.51, the tail's final at t+1.2 (after the hold would have closed). Exactly one command fires, the longer one with its tail slot, at or after the tail final's delivery frame. The head never fires alone. | Run: `STAGE` exits 0 and prints `drive-check: partial-hold-tail ok`. | no | issue #207 trace 1 |
| A2 | A window-length tail is not lost. With bufferWindow 2 and eager off: a head that alone matches nothing above minScore, its final at t, a non-empty partial at t+0.51, the tail's final at t+2.22 (after the window would have closed). Exactly one command fires, the full command, at or after the tail final's delivery frame. | Run: `STAGE` prints `drive-check: partial-window-tail ok`. | no | issue #207 case 2 |
| A3 | The wait is bounded. Head final at t, non-empty partials up to t+0.5, no final after. The buffer flushes, firing what main fires for the head alone, on the first frame at or after t+0.5+bufferWindow, and never later. | Run: `STAGE` prints `drive-check: partial-no-final ok`. | no | §2 In 1 |
| A4 | An empty final ends the wait. Head final at t, non-empty partial at t+0.26, an empty final at t+1.2 with the hold already past. The head fires on the empty final's delivery frame or the next, and only once. | Run: `STAGE` prints `drive-check: partial-empty-final ok`. | no | §2 In 1 |
| A5 | Silence partials change nothing. Head final at t, then only empty partials. The fire frame and the fired command equal main's for the same timeline. | Run: `STAGE` prints `drive-check: partial-silence ok`. | no | §2 In 4 |
| A6 | Every existing drive-check world still passes. | Run: `STAGE` exits 0, and every world line that `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" main .scratch/pht/main recogniser && (cd .scratch/pht/main && dotnet build -v q --nologo && dotnet run --no-build -- --joined drive-check)` prints as `ok` also prints `ok` on the tree. | no | regression |
| A7 | The Editor path holds the same rule, and the edges keep today's behaviour: the A1 and A2 outcomes; FlushPendingBuffer with speech in progress flushes at once; bufferWindow 0 ignores partials; a partial with an empty buffer starts nothing; after the SpeechRecogniser is swapped or the component disabled, a partial on the old recogniser has no effect; LastPartialResult still records the last partial. | Run: `HOST EditMode PlayMode --filter "PartialHolds"` prints a non-zero total and `result: green`, and its tests cover each listed case (checked by the G2 reviewer against the test names). | no | §2 In 3-4 |
| A8 | No regression on the audio bench. | Run: `AB --a "--ref main --buffer eager --window 2" --b "--ref WORKTREE --buffer eager --window 2" --out .scratch/pht/ab` and `AB --a "--ref main" --b "--ref WORKTREE" --out .scratch/pht/ab-default` each exit 0 with `verdict: no regression found` in their `ab-report.md`. | no | adr-0008 (a TTS A/B can stop a regression) |
| A9 | No new public API or serialized field. | Run: `git diff main -- Runtime/ \| grep -E '^\+.*(\[SerializeField\]\|\bpublic\b)'` prints nothing, and the Samples~ compile gate (Planning~/verification-recipe.md, "Compiling Samples~") prints `0 Error(s)`. | no | the human's ruling |
| A10 | Untouched outside scope. | Run: `git diff --stat main -- "NativeBridge~" "Tests~/Fixtures/audio"` prints nothing. | no | §2 Out 3 |
| A11 | The docs tell the truth. command-recognition.md states the rule and the bound, and no longer claims a held match fires ~0.6 s after the speaker stops when speech continued. KNOWN_LIMITATIONS states the merge trade-off with a repro. CHANGELOG [Unreleased] cites #207. Nothing in Documentation~/ still says partials never reach the command layer outside the Editor. | Agent: an agent that did not write the work reads the diff against §2 In 1-5 and the shipped code, and reports each doc claim true or false. | no | §2 In 5 |

Done also holds kernel rule 4's Done term.

## 5. Open questions

1. A1–A5's timings are on the rig's frame clock. The builder picks commands from the drive-check grammar (Joined.cs) or defines them in the world, and sets the recogniser fields the way the rig already reads them. Settled by trying.
2. Whether a drive-check world can set prefixHoldSeconds and eagerFlushOnCompleteMatch without a rig change beyond Planning~/. If it cannot, the rig change stays under Planning~/features/coverage-in-selection/ab-rig/. Settled by trying.

Look-list (not criteria): on the Quest headset, re-run the issue comment's head–tail gap table (0.36–0.99 s) on the landed tree; the human's, per the Human check.
