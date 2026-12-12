# r5-recorder-scene: ready, waiting on the human

The build is ready. It is not at a dead end. It stops at two gates the human holds.

1. **The full check waits for the Unity Editor to be free.** The standing stop comes from the human's words at G0 of r5-recorder: "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open". The requirements' Scope carries it. The full check drives Unity through `host_run.py`, so the build has not run it. When the human says the Editor is free, the build runs `self-capped: py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main` on the pull request's head. It then marks the pull request ready.
2. **A15 is held for the human.** A15 is the Quest check on the hold-list. Its steps are in `Planning~/features/r5-recorder-scene/recorder/README.md`, "Build to device", "Run a session", "Pull into the store" and "The on-device check (A15)". The landing waits for the human's verdict on it.

## Evidence laid out

- Every Run proof passes. `bash Planning~/features/r5-recorder-scene/prove.sh` prints PASS for A1, A3 to A9, A11, A12 and A2, and exits 0. It runs with no Unity and no device and writes only under `.scratch/`.
- The independent review passed A8 (agent half), A10, A12 (agent half), A13, A14, the store contract and A2, with no blocking finding. Its non-blocking findings and what became of them are in the trail and in `landing.md`.
- `landing.md` holds the trade-offs, the look-list and the one follow-up.
