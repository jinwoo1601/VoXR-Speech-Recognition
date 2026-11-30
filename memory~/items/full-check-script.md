---
slug: full-check-script
kind: deferral
route: light-lane
status: open
checked: 2026-11-30
raised: 2026-11-30; harness-hub, the harness migration (245ec12), the human's "host_run now, script later (Recommended)"
title: Planning~/host-run/full_check.py restores the full gate, and the check tests the build's tree, not the main checkout
---

The migration's Full check is `py "Planning~/host-run/host_run.py" EditMode PlayMode && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`, a subset of the 1.x gate. Two gaps:

1. Write `Planning~/host-run/full_check.py` (stdlib only) and make the Full check line call it, then meta_check. It runs `host_run.py EditMode PlayMode` and passes its exit code through; fails if `git status --short` shows `Tests` or `Tests.meta`; reads `git diff --name-only <base>...HEAD`; when `NativeBridge~/` or a source confgen links (`NativeBridge~/harness/confgen/confgen.csproj`) changed, runs the arm64 build (`Planning~/verification-recipe.md`, "Building NativeBridge") and the old Command 3 desktop chain through `C:/Program Files/Git/bin/bash.exe -c`; green is exit 0, the `.so` built and 52/52 transcripts matching; a transcript mismatch exits 3, a stop for the human, never a re-pin of `NativeBridge~/harness/expectations.json`; when `Runtime/**.cs` or `Samples~/` changed, runs the old Command 4 `dotnet build`, green `0 Error(s)`. The 1.x Commands text is in the undo archive `D:\Workspace\VoXR-Speech-Recognition.harness-pre-migrate-20261130T071852.zip` (`.claude/bindings/unity.md`).
2. The host `D:\Workspace\VoXR TestGround` loads this package by a `file:` dependency on this main checkout, so a build's check in `.claude/worktrees/<name>` tests the main checkout's code, not the tree's. Make the check point the host at the tree under test (and back), or run it against a host copy, so the proven tree is the tree that lands.
