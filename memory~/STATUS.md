# STATUS — VoXR-Speech-Recognition

updated: 2026-12-11

## Current

- **`main`**: head 0e87814 · last landed unity-slot (https://github.com/jinwoo1601/VoXR-Speech-Recognition/pull/229); `v2.0.0`; RSE-2 held; Quest check of #213 pending (the human); R17: rescore PR #217, partial words PR #218 (A17 passed; gated rerun: 0 wrong fires, no group resolves 1 %); parked until R5 by the human 2026-12-04 (item r17-runtime); R5 (design PR #226): r5-assembler merged (PR #228); r5-tap ready, full check green on cf20418, held on A13, the human's Quest check with the probe (the human 2026-12-11: "R5 tap waits for my headset work"); r5-recorder-scene after r5-tap; the human's 2026-12-10 stop-before-Unity instruction withdrawn 2026-12-11 ("Go for upgrade. Withdraw my instruction"); consumer round 2026-12-11: harness 0.5.5, harness-unity 0.2.0 installed, Unity slot adoption building as unity-slot. `[Unreleased]`: #143–#154, #160, #161, #178, #185, batch B, EPR-11, #193, batches C–E, #198–#201, #205, #206, #212, #213, #214, #215, #217, #218, #220, #222, #223, #224, #227, #228.
- **`lab-next-level-probes`**: (lab, marker branch, never checked out): Phase B probes in `.scratch/lab-next-level-probes/`; next: probe plan.
- **`release`**: held by the human 2026-10-13 (RSE-1 first when it resumes; `2.1.0` proposed).
- **`plan`**: next-level rulings (`Planning~/research/2026-09-05-next-level/05-rulings.md`): A done; B probes none run; C: R1 merged, audio bench 5/5 merged (PR #206 last), R5 designed (`Planning~/design-docs/r5-recorder/design.md`, PR #226; r5-assembler merged PR #228; r5-tap held on the human's Quest check; r5-recorder-scene after it; the device build and the sessions are the human's) and R4 negative corpora not started; D: R11, R15+R14 merged; R17 instrumented (PR #215), designed (PR #216), rescored (PR #217), partial words (PR #218), parked until R5; R12, R22, R41, R30, model download-on-demand not started.
- **`r5-tap`**: entry requirements · kind development · branch worktree-r5-tap · tree D:/Workspace/VoXR-Speech-Recognition/.claude/worktrees/r5-tap · trail Planning~/features/r5-tap/trail.md · session ea87f410-3ace-4dfc-bde7-40d6e67a7375
