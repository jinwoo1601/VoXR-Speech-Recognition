---
slug: unity-slot
kind: feature
route: light-lane
status: taken unity-slot
checked: 2026-12-11
raised: 2026-12-11; harness consumer round (harness 0.5.5, harness-unity 0.2.0), the human: "Go for upgrade"
title: Adopt harness-unity 0.2.0's Unity slot: CLAUDE.md Unity runs line, self-capped Full check, host_run.py via unity_slot.py
---

The consumer round from the harness main session, 2026-12-11, step 4, per `D:/Workspace/harness/plugins/harness-unity/templates/claude-md-lines.md`. The human in the VoXR main session, 2026-12-11: "Go for upgrade". Plugins are already updated (harness 0.5.5, harness-unity 0.2.0), kernel current, pre-commit reinstalled, doctor PASS.

1. CLAUDE.md, Verification: add the `Unity runs` line (every command that starts Unity runs through `python3 "D:/Workspace/harness/plugins/harness-unity/scripts/unity_slot.py" --project <Unity project folder> -- <command>`), worded as the template gives it.
2. The Full check line drives Unity on "D:\Workspace\VoXR TestGround" through `Planning~/host-run/host_run.py`, so it starts with `self-capped:`. host_run.py's Unity steps run through unity_slot.py with `--project "D:\Workspace\VoXR TestGround"`; any other heavy step through the harness plugin's `run.py`. The Fast check, which also runs host_run.py, runs its Unity steps the same way.
3. `.claude/settings.json`: add the allow rules `Bash(python3 "D:/Workspace/harness/plugins/harness-unity/scripts/unity_slot.py":*)` and its `py` twin, beside the existing meta_check.py rules (the human approved this settings edit in the main session).
4. The project's own host lock, `.scratch/host-lock/`, overlaps the slot. Its owner file now names a dead pid (30768, tree r5-tap, start 2026-12-10T23:58:01Z; the harness session saw 16772 from cross-command-sound-alike earlier). Check how host_run.py treats a stale owner, and keep or retire the host lock so the two cannot deadlock or double-hold; record the choice in the trail.
5. `Planning~/verification-recipe.md` and any doc naming the host-run steps are brought in line.
