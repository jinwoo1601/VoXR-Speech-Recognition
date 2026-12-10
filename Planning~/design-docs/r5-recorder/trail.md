| ts | phase | decision | why | evidence | result |
|---|---|---|---|---|---|
| 2026-12-10T10:58Z | G0 | entry design, kind development: items `r5-recorder` | start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open | memory~/items/r5-recorder.md | open |
| 2026-12-10T11:04Z | design | the human's direction relayed by the main session: stop before any step that needs the Unity Editor open, at every stage | "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open" | message from the main session, 2026-12-10 | standing; the design stage needs no Editor |
| 2026-12-10T11:04Z | design | the recordings and their manifest live in a private store outside the public package repo | "Private store (Recommended)" | adr-0015; `gh repo view`: visibility PUBLIC | ruled |
| 2026-12-10T11:04Z | design | capture through a dormant internal tap in the bridge at the ring buffer's producer side | "Native tap (Recommended)" | adr-0016; `NativeBridge~/src/audio_capture_audiorecord.cpp`:67-85, :201 | ruled |
| 2026-12-10T11:04Z | design | the pilot is 2 speakers x the 16 fixture phrases in the quiet condition only | "Quiet only (Recommended)" | adr-0017 | ruled |
| 2026-12-10T11:04Z | design | speech bounds on human takes come from a pinned offline detector, with flagged takes reviewed by a person | "Pinned detector + review (Recommended)" | adr-0018; audio-bench adr-0006 open item | ruled |
| 2026-12-10T11:20Z | design | the design doc drafted in the systems form with adr-0015 to adr-0018, and presented for the lock | the four rulings above; the rest settled from the sources the doc cites | Planning~/design-docs/r5-recorder/design.md | awaiting G1 |
| 2026-12-10T11:15Z | G1 | the design locked, with backlog rows r5-tap, r5-assembler and r5-recorder-scene | "lock it" | Planning~/design-docs/r5-recorder/design.md | locked |
