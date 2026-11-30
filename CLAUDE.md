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
- Full check: py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main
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
