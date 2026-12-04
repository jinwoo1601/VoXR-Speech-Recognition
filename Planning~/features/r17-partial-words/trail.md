| ts | phase | decision | why | evidence | result |
|---|---|---|---|---|---|
| 2026-12-04T04:28Z | G1 | design locked: design.md, adr-0009; backlog rows r17-rescore, r17-partial-words, r17-runtime | "Lock it" | Planning~/design-docs/r17-eager-commit/design.md | locked |
| 2026-12-04T07:10Z | G0 | entry requirements, kind development | Merged | the human's words | open |
| 2026-12-04T07:16Z | requirements | the partial-words switch is internal only: no public or inspector surface; the bench and tests turn it on; the Quest check here confirms nothing changes with it off; the on-device per-partial cost read waits for r17-runtime's public opt-in | "Internal only (Recommended)" | the human's answer in session to: how should the switch be exposed? | ruled |
| 2026-12-04T07:16Z | requirements | on any verdict everything lands (switch, harness flag, gated probe); the landing waits only for the held Quest check, not for the verdict; the verdict and T are recorded in the trail and decide whether r17-runtime opens | "Everything lands (Recommended)" | the human's answer in session to: if the verdict kills R17, what lands? | ruled |
| 2026-12-04T07:37Z | G1 | requirements locked: requirements.md, A1-A19, A17 held (Quest check) | "Lock it" | Planning~/features/r17-partial-words/requirements.md | locked |
| 2026-12-04T07:37Z | build | launched the build session r17-partial-words (pstack) under Planning~/features/r17-partial-words/contract.md | the grant is on record | Planning~/features/r17-partial-words/contract.md | launched |
