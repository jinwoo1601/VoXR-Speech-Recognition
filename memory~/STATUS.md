# STATUS — VoXR-Speech-Recognition

updated: 2026-11-30

## Current

- **`main`**: at 3e7545e (the harness 2.0 migration, PR #203 merged as 245ec12; memory~ rename); `v2.0.0`; RSE-2 held; next: item full-check-script (building). `[Unreleased]`: #143–#154, #160, #161, #178, #185, batch B, EPR-11, #193, batches C–E, #198–#201.
- **`lab-next-level-probes`**: (lab, marker branch, never checked out): Phase B probes in `.scratch/lab-next-level-probes/`; next: probe plan.
- **`release`**: held by the human 2026-10-13 (RSE-1 first when it resumes; `2.1.0` proposed).
- **Open issues:** none from the plan; follow-ups in `## Deferred` and `memory/backlog-candidates.md`.
- **Plan of action** (2026-09-06 rulings, `Planning~/research/2026-09-05-next-level/05-rulings.md`): Phase A complete (#143–#148, #150, #153, #154 merged).
  - Phase B probes, re-ruled 2026-10-13, none run: suspect field-trigger table; TTS NCE/ECE dry run; Quest cough VAD test; Quest adb audio-effects session.
  - Phase C instruments: R1 merged (#177 parser half, #178 recogniser half; Phase D unblocked); R5 human corpus and R4 negative corpus not started.
  - Phase D after R1: R11 merged (#185), R15+R14 AGC/filter unit merged (#193); not started: R17 partials, R12 N-best, R22 union grammar, R41 lgraph, R30 listening states, model download-on-demand.
- **`feat-bench-voices`**: feature, 1.x: Kokoro voices; phase 2 built, checks green, held at GATE for BPM-3; own tree D:/Workspace/VoXR-Speech-Recognition.trees/feat-bench-voices with uncommitted phase-2 changes; next: the human rules whether it re-enters under 2.0 (commit phase 2, take main in, lock its requirements at G1) or is dropped
- **`full-check-script`**: entry build · kind development · branch worktree-full-check-script · tree D:/Workspace/VoXR-Speech-Recognition/.claude/worktrees/full-check-script · trail Planning~/features/full-check-script/trail.md · session 01b697e8-7eae-4f50-9541-de6cfaa7e385
