| ts | phase | decision | why | evidence | result |
|---|---|---|---|---|---|
| 2026-12-10T11:15Z | G1 | the design locked, with backlog rows r5-tap, r5-assembler and r5-recorder-scene | "lock it" | Planning~/design-docs/r5-recorder/design.md | locked |
| 2026-12-10T11:19Z | G0 | entry requirements, kind development | r5 recorder merged | the human's words | open |
| 2026-12-10T11:40Z | requirements | the tap's on-device Quest check is driven by a small device probe shipped in r5-tap, in a folder Unity does not import; the landing waits for the human's verdict, as adr-0016 says | "Probe in r5-tap (Recommended)" | Planning~/design-docs/r5-recorder/decisions/adr-0016-native-tap.md, Consequences | ruled |
| 2026-12-10T11:40Z | requirements | the standing direction holds for r5-tap: the build stops before any step that needs the Unity Editor open (host runs, the fast and full checks, device builds) | "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open" | message from the main session, 2026-12-10; memory~/STATUS.md | standing |
| 2026-12-10T21:57Z | G1 | the requirements locked: 14 criteria, A13 held (the Quest check) | "Lock it" | Planning~/features/r5-tap/requirements.md | locked |
| 2026-12-10T21:57Z | build | launched the build session r5-tap (pstack) under Planning~/features/r5-tap/contract.md | the grant is on record | Planning~/features/r5-tap/contract.md | launched |
