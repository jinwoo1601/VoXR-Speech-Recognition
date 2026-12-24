# Build contract - doubled-digits

The harness's launch call filled this contract from its fixed text, the launch's arguments and the project's CLAUDE.md. It states outcomes and limits only: how the build plans, splits, reviews and verifies is the builder's, inside the limits that terms 2 and 4 and the landing set, which win over the builder's own process.

**The builder** is pstack, started by its skill `pstack:poteto-mode` naming this contract.

## 1. The goal

The items the trail's G0 rows name, each at `memory~/items/<slug>.md` in the main checkout. Small work that proves not small goes back for requirements: the build stops and reports BLOCKED saying so. The build never edits the goal; where the build shows it wrong, the build stops by term 5. The build and its subagents read the goal and each doc it cites by its headings first: they list them with Grep (`^#`, with line numbers), then Read only the sections the work needs, by offset and limit, and read a doc whole only where its listing shows it short; each subagent's brief says so.

## 2. Done

- Every acceptance criterion proven by the proof it names.
- The project's full check, `self-capped: py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`, green on the tree that lands, proven as the landing below says.
- A verdict from an agent that did not write the code, briefed from the goal and the diff only: one review round, and a re-review only of a fix to a blocking finding.

Criteria on the project's hold-list (on-device Quest criteria (the Human check); a re-pin of NativeBridge~/harness/expectations.json; a person's listening approval of new TTS voices (bench-voices A16)) wait for the human: at such a criterion the build stops at ready with the evidence laid out, and reports BLOCKED naming the criterion and its evidence. What a person might want to see beyond that goes in the landing note as a look-list.

## 3. The grant

Everything reversible inside the work's own tree and its branch `worktree-doubled-digits-we6pd8cj`: commits, taking in the main branch `main`, and the landing below. The build and its subagents read a file outside this tree with the Read tool and never cd out of it: a cd into the main checkout keeps that directory, and Claude Code then refuses the session's later commands; each subagent's brief says so. The build runs in the background, where no one answers a permission prompt: the build and every subagent run only commands the project's allow rules already cover, prove behaviour through the project's own tests, and leave unrun any command that would ask; each subagent's brief says so. Never the human's acts: a release, a publish, a consumer round, a push to a remote's main branch where the project reserves it, a delete outside the work's own place, an edit to the human's settings.

## 4. The record

- The trail `Planning~/features/doubled-digits/trail.md`, continued with one row per choice, each row's ts the UTC time as `YYYY-MM-DDTHH:MMZ`, its last row the landing.
- A landing note at `Planning~/features/doubled-digits/landing.md`, at most a screen: why, what changed, scope, trade-offs, what it could break, how it was proven, and its follow-ups one per line under the heading `## Follow-ups`, or `- None.` there. Each follow-up line is filed as a backlog item, so each line must name a defect the build found and could not fix in scope, as a concrete fault; trade-offs, ideas, unprobed worries and a reviewer's non-blocking notes stay in the note's prose and file nothing.

## 5. The way out

At a real dead end the build stops, writes up why at `Planning~/features/doubled-digits/blocked.md`, and reports BLOCKED. A duration is not a finish condition. A wait on a lock or a slot is not a dead end: the build runs the waiting command as a background command, so no tool call's time limit ends the wait, and goes on when it ends. The human's ruling on a BLOCKED goes in the trail as a row with phase `ruling`, the words verbatim in its why, before the build goes on.

## The landing

The landing rule is forge. The build pushes its own branch `worktree-doubled-digits-we6pd8cj`, never the main branch, opens a pull request by the forge's CLI, and proves the pull request's head: the full check green on the commit that is its head, the trail's report row in it. Who merges is the human, who presses merge on GitHub: the build merges nothing and reports the pull request. How it ended is `pr <url>`; the main session's tick puts the pull request on the work's record, and when it sees it merged marks the record landed with it, writes the dated-note entry and closes the record.

## The report

The build ends with exactly one of two lines, in plain ASCII:

- `FINISHED - doubled-digits; <how it ended>; note Planning~/features/doubled-digits/landing.md`, how it ended as the landing above says.
- `BLOCKED - doubled-digits; <one-line reason>; write-up Planning~/features/doubled-digits/blocked.md`.

Each line is also a trail row with phase `report` and the line as its decision, and that row is the trail's last. Send the line to the main session, `VoXR`, by Claude Code's cross-session messaging. When the build starts, and when it goes on after a ruling on its BLOCKED, it first sends the main session the line `BUILDING - doubled-digits` the same way, so the main session watches it.
