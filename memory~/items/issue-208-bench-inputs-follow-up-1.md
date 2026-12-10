---
slug: issue-208-bench-inputs-follow-up-1
kind: deferral
route: untriaged
status: open
checked: 2026-12-10
raised: 2026-12-10; issue-208-bench-inputs landing note
title: Command 3 in `Planning~/verification-recipe.md` and `NativeBridge~/harness/README.md` names `C:/Program Files/Unity/Hub/
---

Command 3 in `Planning~/verification-recipe.md` and `NativeBridge~/harness/README.md` names `C:/Program Files/Unity/Hub/Editor/6000.3.7f1/.../cmake/3.22.1/bin/cmake.exe`, which is not installed on the host (6000.4.7f1 is), so Command 3 fails at its `ls -d` check.

From Planning~/features/issue-208-bench-inputs/landing.md of issue-208-bench-inputs.
