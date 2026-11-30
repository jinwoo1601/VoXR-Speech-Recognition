---
slug: full-check-script-follow-up-1
kind: deferral
route: untriaged
status: open
checked: 2026-11-30
raised: 2026-11-30; full-check-script landing note
title: A gate run that triggers the native build can exceed the 10-minute foreground Bash limit, so split the call or add a res
---

A gate run that triggers the native build can exceed the 10-minute foreground Bash limit, so split the call or add a resumable mode if a build hits it.

From Planning~/features/full-check-script/landing.md of full-check-script.
