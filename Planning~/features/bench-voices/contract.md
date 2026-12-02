# Build contract - bench-voices

The harness's launch call filled this contract from its fixed text, the launch's arguments and the project's CLAUDE.md. It states outcomes only: how the build plans, splits, reviews and verifies is the builder's.

**The builder** is pstack, started by its skill `pstack:poteto-mode` naming this contract.

## 1. The goal

The locked requirements doc `Planning~/features/bench-voices/requirements.md`. The build never edits the goal; where the build shows it wrong, the build stops by term 5.

## 2. Done

- Every acceptance criterion proven by the proof it names.
- The project's full check, `py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`, green on the tree that lands.
- A verdict from an agent that did not write the code, briefed from the goal and the diff only.

Criteria on the project's hold-list (on-device Quest criteria (the Human check); a re-pin of NativeBridge~/harness/expectations.json; a person's listening approval of new TTS voices (bench-voices A16)) wait for the human: at such a criterion the build stops at ready with the evidence laid out, and reports BLOCKED naming the criterion and its evidence. What a person might want to see beyond that goes in the landing note as a look-list.

## 3. The grant

Everything reversible inside the work's own tree and its branch `worktree-bench-voices`: commits, taking in the main branch `main`, and the landing below. The build and its subagents read a file outside this tree with the Read tool and never cd out of it: a cd into the main checkout keeps that directory, and Claude Code then refuses the session's later commands; each subagent's brief says so. Never the human's acts: a release, a publish, a consumer round, a push to a remote's main branch where the project reserves it, a delete outside the work's own place, an edit to the human's settings.

## 4. The record

- The trail `Planning~/features/bench-voices/trail.md`, continued with one row per choice, each row's ts the UTC time as `YYYY-MM-DDTHH:MMZ`, its last row the landing.
- A landing note at `Planning~/features/bench-voices/landing.md`, at most a screen: why, what changed, scope, trade-offs, what it could break, how it was proven, and its follow-ups one per line under the heading `## Follow-ups`, or `- None.` there.

## 5. The way out

At a real dead end the build stops, writes up why at `Planning~/features/bench-voices/blocked.md`, and reports BLOCKED. A duration is not a finish condition. The human's ruling on a BLOCKED goes in the trail as a row with phase `ruling`, the words verbatim in its why, before the build goes on.

## The landing

The landing rule is forge. The build pushes its own branch `worktree-bench-voices`, never the main branch, opens a pull request by the forge's CLI, and proves the pull request's head: the full check green on the commit that is its head, the trail's report row in it. Who merges is the human, who presses merge on GitHub: the build merges nothing and reports the pull request. How it ended is `pr <url>`; the main session removes the STATUS line and writes the dated-note entry when it sees the pull request merged.

## The report

The build ends with exactly one of two lines, in plain ASCII:

- `FINISHED - bench-voices; <how it ended>; note Planning~/features/bench-voices/landing.md`, how it ended as the landing above says.
- `BLOCKED - bench-voices; <one-line reason>; write-up Planning~/features/bench-voices/blocked.md`.

Each line is also a trail row with phase `report` and the line as its decision, and that row is the trail's last. No main session was live when the build was launched: the trail's report row is the report, and the main session's tick reads it.
