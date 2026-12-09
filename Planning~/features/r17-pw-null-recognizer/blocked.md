# Blocked - r17-pw-null-recognizer

The human waived the Quest check ("Waive it. Land it."). The build took in main, opened pull request #223 and ran the full check on its head, da97ce2. That run stopped for the human, so #223 is back in draft.

## What happened

- `full_check.py --base main` exited 3. EditMode passed 252/252. PlayMode was killed at its 360 s bound (`PlayMode: not green — timeout 360s`).
- The stop line reads `PlayMode Unity killed after timeout 360s; D:/Workspace/VoXR TestGround/Temp/UnityLockfile present — pre-run bytes in D:/Workspace/VoXR-Speech-Recognition/.scratch/host-lock/rest/`.
- The suite was still running when it was killed (last tests in `VoxrEagerCommitTests`), so it ran slow rather than hanging. Main brought PlayMode from 810 tests to about 912. On 6c86066, before the merge, PlayMode took 133 s.
- During the run another project's Unity was open, `D:\Workspace\VR FTL-Like 3.trees\arm-consoles` (pid 1836, with two asset-import workers), started at 07:41-07:42 local, just before this run. It was competing for the CPU. That this caused the timeout is an inference, not a measurement.

## State of the host (read-only checks)

- TestGround's `Packages/manifest.json` and `Packages/packages-lock.json` are `cmp`-equal to `rest/`, so the packages are already restored.
- The host lock is free. Its process, pid 11996, has exited.
- This tree has `Tests~` and no `Tests`, and `git status` is clean.
- The one leftover is `D:/Workspace/VoXR TestGround/Temp/UnityLockfile`, dated 07:45 local, which is this run's PlayMode start. No running Unity has TestGround open, so it is stale. Every later `host_run.py` refuses to start until it is gone.

## What the human does

1. Recovery, recipe step 5, which is yours. With no Unity open on TestGround, delete `D:/Workspace/VoXR TestGround/Temp/UnityLockfile`. Nothing else needs restoring.
2. Tell the build to go on, ideally with the other project's Editor closed. The build then re-runs the full check on #223's head and marks #223 ready.

If PlayMode still runs past 360 s with nothing else open, the bound in `host_run.py` is too tight for the merged suite. Raising it changes the project's check, so it needs your ruling.
