# Landing note: unity-slot

**Why.** The harness consumer round (harness 0.5.5, harness-unity 0.2.0; the human: "Go for upgrade") has every command that starts Unity run through harness-unity's `unity_slot.py`. The slot allows one run per Unity project folder on the machine, serves waiters in order, waits while an Editor it did not start has the folder open, and runs under a heavy slot. Item `memory~/items/unity-slot.md`.

**What changed.**
- `host_run.py` re-runs itself through `unity_slot.py --project "D:/Workspace/VoXR TestGround"`, so the whole bracket holds one project slot: the at-rest read, the repoint, the `Tests~` rename, both Unity runs and the restore. The project's own host lock is retired. `--wait`, the `owner` file and exit 2 BLOCKED are gone, and the snapshots move to `<hub>/.scratch/host-run/rest/`.
- `full_check.py` runs its other heavy steps through the harness's `run.py`: the arm64 build, the desktop build chain, the desktop harness and the samples `dotnet build`. A `run.py` that did not run the command is a red gate, never read as a transcript mismatch.
- In `CLAUDE.md`, the `Unity runs` line is added in the template's words, and the Full check starts with `self-capped:`. `.claude/settings.json` allows `unity_slot.py`, under both `python3` and `py`. The recipe's binding 1 is updated and carries a dated note.

**Item 4, the stale owner.** The owner pid 30768 never blocked anything. The lock was an OS byte lock that dies with its process, and `owner` was only a label. Two locks on one host could invert, and a slot taken per Unity step leaves a gap between EditMode and PlayMode. So the build retired the lock rather than keeping both.

**Trade-offs, and what it could break.**
- **Needs the human's eye.** Design `parallel-trees.md` H2 says a run waits a bound and then reports BLOCKED. The slot waits with no bound and never reports BLOCKED, as the adopted template says. An Editor left open on TestGround now makes every host run, landings included, wait until it closes. The design doc is untouched. Overruling this, or recording it as a dated note on H2, is the human's call.
- **Open trees.** Trees cut before this lands keep the old `host_run.py` and its lock. An old run and a new run don't exclude each other, and the second one stops on the at-rest read (exit 3). Each open tree should take in main before its next host run.
- An interrupted host run exits with the interrupt's own status. The inner bracket still restores the host.

**How it was proven.**
- **Full check on 5699771.** Green: EditMode 255/255, PlayMode 934/934, resolved from this tree, host at rest and unchanged, with `unity-slot: exit 0` after the bracket. meta-check PASS.
- **The `run.py` route.** `run_heavy` was exercised against the real `run.py`: the JSON parses, the exit passes through, and a missing `run.py` is red. The samples gate ran green through it.
- **Review.** An independent review returned PASS with no blocking finding.
- **Look-list.** One real wait on a busy TestGround (an Editor open while a check runs) has not been observed. Neither has the arm64 or desktop gate through `run.py`.
- **Cleanup.** The hub's unused `.scratch/host-lock/` folder is the human's to delete.

## Follow-ups

- None.
