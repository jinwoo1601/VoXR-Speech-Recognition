# Project Instructions

## Docs

- Design docs: Planning~/design-docs/<topic>/
- Requirements: Planning~/features/<work>/
- Product docs: Documentation~/

## Version control

- System: git
- Main branch: main
- Landing rule: forge
- Who merges: the human, who presses merge on GitHub

## Verification

- Fast check: py "Planning~/host-run/host_run.py" EditMode PlayMode && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main
- Unity runs: every command that starts Unity, such as a host run, `unity test`, `unity build` or `unity run`, runs through `python3 "D:/Workspace/harness/plugins/harness-unity/scripts/unity_slot.py" --project` and the Unity project folder it opens, optionally `--purpose` and what it is for, then `--` and the command; without `--project` the folder is the nearest one at or above the working folder that holds `ProjectSettings/`. The call runs one command per project folder on the machine at a time, in the order they asked, waits while a Unity process it did not start, such as the human's open Editor or a stray batch run, has that folder open, and while the command runs it holds one of the machine's heavy slots, or the one its caller already holds; a call made inside a run that already holds the same folder runs at once on its caller's slots; the unity CLI's commands that talk to an Editor already open, such as `unity command`, start no Unity and need no slot. A build runs the call as a background command and goes on when it ends, however long it waits, rather than stopping BLOCKED. A Full check line that drives Unity starts with `self-capped:` and runs the whole check, or each of its Unity steps, through this call, and any other heavy step through the harness plugin's `run.py`, so the landing holds no heavy slot while its check waits for a project folder. Here `Planning~/host-run/host_run.py` makes this call itself, `--project "D:\Workspace\VoXR TestGround"`, around its whole bracket, so the Fast check and the Full check run it as written.
- Full check: self-capped: py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main
- Human check: on a Quest headset with the host D:\Workspace\VoXR TestGround built to device: mic capture, OnApplicationPause on doff or the system menu, and any native-bridge change; reported deferred, never claimed
- Hold-list: on-device Quest criteria (the Human check); a re-pin of NativeBridge~/harness/expectations.json; a person's listening approval of new TTS voices (bench-voices A16)

## Sessions

- Memory: memory~/
- Trees: native
- Build session: claude-opus-5-5 high

## Documentation (codebase knowledge)

Start at **`Documentation~/index.md`** — the hub with the full table of contents (getting started, guides, and the per-type API reference under `Documentation~/api/`). `documentationUrl` in `package.json` points here too.

Highest-value files when investigating an issue or change:

- **`KNOWN_LIMITATIONS.md`** (repo root) — known constraints with repro steps, root causes, and workarounds. Check here first; a reported "bug" may be a documented limitation.
- **`Documentation~/troubleshooting.md`** — platform support table and common issues/solutions.
- **`Documentation~/native-bridge.md`** — the C++ bridge architecture (its build command is in `Planning~/verification-recipe.md`, "Building NativeBridge"; the `verification` binding's Command 3 says when it runs).
- **`Documentation~/command-recognition.md`** — the audio→command parsing pipeline.
- **`Documentation~/api/`** — authoritative reference for each public type (`speech-recogniser.md`, `command-recogniser.md`, `data-types.md`, `error-codes.md`, …).
