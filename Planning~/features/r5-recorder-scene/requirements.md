---
type: requirements
work: r5-recorder-scene
status: locked
locked: '2026-12-12, the human: "Lock it"'
sources:
  - 'Planning~/design-docs/r5-recorder/design.md (locked 2026-12-10, "lock it"), backlog row r5-recorder-scene'
  - Planning~/design-docs/r5-recorder/decisions/adr-0015-private-store.md, adr-0016-native-tap.md, adr-0017-pilot-quiet-only.md
  - 'Tests~/Fixtures/R5-STORE.md (the store''s file contract, landed with r5-assembler, PR #228)'
  - 'G0, 2026-12-12, the human: "merged" (Planning~/features/r5-recorder-scene/trail.md)'
  - 'requirements, 2026-12-12, the human: "In-headset panel (Recommended)"'
  - 'G0 of r5-recorder, 2026-12-10, the human: "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open"'
---

# r5-recorder-scene requirements

## 1. Why

This work is for the human, who runs the R5 pilot and later the campaign. The pilot is 2 speakers × the 16 fixture phrases, quiet (adr-0017). The campaign is 10 speakers × 30 phrases × 3 conditions, half sealed.

The recorder scene is the on-device half of R5. It prompts phrases on a Quest and records each take as the device's own capture: 48 kHz mono, pre-DSP, through the bridge's tap (r5-tap, PR #230, merged). It writes session folders that the desktop assembler (r5-assembler, PR #228, merged) turns into a corpus manifest. Ruling 1 split the work: "The recorder scene + manifest is delegable engineering; the sessions are human-only" (design, opening paragraph).

The design's one constraint holds here. Each take is the device's own capture, replayable unchanged through the harness, the bench and the rig. Nothing the speaker does may depend on what the recogniser heard (design, opening paragraph; "Retakes and selection"; "Dynamics and failure modes", Selection by recognition).

The scene writes to the contract r5-assembler fixed in `Tests~/Fixtures/R5-STORE.md`. It changes nothing the assembler reads.

## 2. Scope

- In:
  - The recorder. Its sources live in a folder Unity does not import (a `~` folder), with their own runtime assembly and an Editor assembly. One `InternalsVisibleTo` line in `Runtime/AssemblyInfo.cs` grants them internal access, as it did for the r5-tap probe (`Planning~/features/r5-tap/probe/`). The human copies them into the host `D:\Workspace\VoXR TestGround` for a device build (design, "Where it runs").
  - The scene, run in the headset. The human ruled it, quoted in the trail (2026-12-12): "In-headset panel (Recommended)". It is one immersive OpenXR scene with a panel driven by controller buttons through the Input System. The host has com.unity.xr.openxr 1.17.1 and com.unity.inputsystem 1.19.0, and no XR Interaction Toolkit. The operator sets the speaker id, the condition and the phase (pilot or campaign) on the panel. The speaker presses Done. Keep, or Redo with one of the four fixed reasons, is pressed in the headset on the operator's word. Nothing is needed outside the headset.
  - The session flow the design sets: enrollment and liveness; the seeded per-speaker order; takes with lead and tail; the split prompt and the silence prompt; the fixed retake reasons; the hidden live decode with the harness's pinned grammar; the three conditions (design, "Session flow", "Retakes and selection", "Live decode", "Conditions").
  - The session's files, per R5-STORE.md. The take WAVs are 16-bit: each sample is clamped to ±1.0, the clamped samples are counted, and round(x × 32767) is written. `log.jsonl` holds the header and the take records, each line flushed. `sha256.txt` gets a take's line when its WAV closes, before its log record. Each session is one folder under the app's persistent data path.
  - The seeded speaker-split writer. It is a desktop command that writes or extends the store's `speakers.json` from a seeded assignment before a speaker's first take. It never changes an existing entry, and it writes pilot speakers as dev (design, "Sealing"; R5-STORE.md, "The speaker-split list"). The session settled that it is a desktop command: `speakers.json` sits at the store root on the human's machine, the device writes only session folders, and the assembler already refuses a speaker with no entry.
  - The Editor build: a menu item, and a headless `-executeMethod`, in the recorder's Editor assembly. It writes the scene and builds the Quest APK, as the r5-tap probe's `VoxrTapProbeBuild` does.
  - A README with the human's steps: copy into the host, build, install, run a session, and pull into the store.
  - An update to R5-STORE.md. "The human's run order" step 1 names the recorder's device folder and pull command, and the split writer's command to run before the first session. R5-STORE.md documents any key the recorder adds beyond its tables; the contract accepts and ignores such keys.
- Out:
  - The sessions, speaker recruitment, the consent form, adb pulls, device builds and the on-device check: the human (hold-list).
  - The title audio clip for the game-audio condition: the human (design, "Status and open items"). The scene takes a supplied clip. The pilot is quiet only (adr-0017).
  - The 14 campaign phrases: the campaign's requirements. The exertion protocol: the campaign.
  - The assembler, the corpus manifest and the agreement report: r5-assembler (landed). This work does not change `Tests~/Fixtures/assemble.py` or `prompts-pilot.json`.
  - The tap: r5-tap (landed).
  - The rig's blockwise bootstrap by speaker: the campaign's rig work, under joined-rig.
  - The bench's truth-check on human bounds (`memory~/items/r5-assembler-follow-up-1.md`): the audio bench.
  - Any public API.
- Depends on: r5-tap (merged, PR #230) and r5-assembler (merged, PR #228), both on main.
- The standing stop. The human said it at G0 of r5-recorder, and the design's "Status and open items" keeps it standing. The build stops right before any step that needs the Unity Editor open. Those steps are `host_run.py`, the fast check and the full check (both drive Unity through `host_run.py`), and any device build. The builder runs every Unity-free proof, then stops at ready and reports. The full check on the landing tree runs only once the human says the Editor is free. The landing also waits for the held on-device criterion (A15).

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

Only A15 is on the project's hold-list (on-device Quest criteria). Every other row's Held is no.

The commands below call the desktop driver and the split writer's self-check by role; their names are the builder's, and the landing note gives the exact lines.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Compile. The recorder's runtime and Editor assemblies compile with `Runtime/` as Unity would, as separate assemblies, with no Editor. Without the `InternalsVisibleTo` line they fail to compile (CS0122), so the grant is what admits them. | Run: an out-of-band `dotnet build` of the recorder's compile project against binding 3's reference set (`Planning~/verification-recipe.md`, "Compiling Samples~"; the r5-tap probe's `compile/` is the model), with `--artifacts-path .scratch/r5-recorder-compile`. It shows `Build succeeded` and `0 Error(s)`. With the line removed, it shows a CS0122 error. | no | design, "Where it runs" |
| A2 | Unity does not import it, and nothing else in the package changes. | Run: `git diff --name-only main...HEAD \| grep -v '~/'` prints only `Runtime/AssemblyInfo.cs`. `git diff main...HEAD -- Runtime/ \| grep -E '^\+.*\bpublic\b'` prints nothing. `git diff --stat main...HEAD -- Tests~/Fixtures/audio Tests~/Fixtures/assemble.py Tests~/Fixtures/prompts-pilot.json NativeBridge~/harness/expectations.json` prints nothing. `git diff --name-only main...HEAD \| grep -ci '\.wav$'` prints 0. | no | design, "Where it runs", "Boundaries" (Takes); adr-0015 |
| A3 | The store round trip. A session written by the recorder's own session and file-writing code is a store the assembler accepts. A desktop driver with no Unity runs that code through a session of all 16 pilot prompts. It feeds each take the TTS fixture audio of its prompt as the captured samples. The session has one Redo, one take flagged with a tap overflow, and one prompt left with no ok take. The split writer writes `speakers.json`. | Run: the driver writes `.scratch/r5-recorder/store`. Then `py Tests~/Fixtures/assemble.py .scratch/r5-recorder/store --out .scratch/r5-recorder/out` exits 0. It prints exactly one `missing:` line, for the prompt left without an ok take, and every manifest case names the written session. `sha256sum -c sha256.txt`, run inside the session folder, prints OK for every file. | no | design, "Take files and the log"; R5-STORE.md |
| A4 | Take audio is sample-exact. A crafted float stream is fed as one take, including samples beyond ±1.0. The WAV's samples equal round(clamp(x, −1, 1) × 32767). The record's `clipped` equals the count of samples beyond ±1.0. `cue` and `done` equal the fed cue and press positions. At least 24000 samples (0.5 s) precede `cue`. Exactly 48000 samples (1.0 s) follow `done`. `samples` equals the WAV's sample count. | Run: the driver's sample-exact case passes. | no | design, "Session flow" (A take), "Take files and the log" (Format) |
| A5 | The log header and the pinned grammar. The header holds every key R5-STORE.md's header table names, with `capture` exactly the table's object. The grammar the live decode is given equals the `grammar` list in `NativeBridge~/harness/expectations.json`, entry for entry. `grammarSha256` is the SHA-256 of the JSON text passed to the bridge. `promptsSha256` equals the hash of `Tests~/Fixtures/prompts-pilot.json` with CRLF replaced by LF. | Run: the driver prints `grammar matches pin (<n> entries)`, with n the pin's count. The assembler run in A3 accepting the session confirms the prompt hash and the header keys. | no | design, "Live decode", "Take files and the log" (The session log header) |
| A6 | The seeded order. In each session every prompt of the list is presented exactly once before any is repeated, retakes aside. The same speaker and seed give the same order. The seed is in the header. Two different speakers get different orders. | Run: the driver's order case passes. | no | design, "Session flow" (Order); "Dynamics and failure modes" (Order and fatigue effects) |
| A7 | Retakes and invalid takes. Redo accepts only `misread`, `cough-or-noise`, `spoke-before-cue` and `interrupted`. Every take is kept: no take file is overwritten, renamed or removed, and take numbers count up from 1 per prompt per session. A take with either overflow flag is logged with its flag, and the same prompt is presented again. A take cut by the app pausing (OnApplicationPause, on a doff or the system menu) is kept and logged `redo` with reason `interrupted`, and the prompt is presented again on resume. These last two behaviours are session decisions: the design leaves them open, and an overflowed or cut take must not silently become a gap. | Run: the driver's retake case passes. A SHA-256 listing of the session folder, taken before and after a Redo, shows only additions. | no | design, "Retakes and selection"; adr-0016 (overflow invalidates a take); R5-STORE.md, take record |
| A8 | The split and silence prompts. The split prompt shows its two segments as two lines with a pause cue between them, and enforces no gap. The silence prompt shows "stay silent" and needs no Done press. Its record's `done` is `cue + silenceSeconds × 48000`, followed by the 1.0 s tail. | Run: the driver's silence case shows the done index and the tail. Agent: the independent reviewer confirms from the code that the split prompt shows both lines with a pause cue and imposes no gap. | no | design, "Session flow"; R5-STORE.md, "Take files" |
| A9 | The speaker split. Given a seed and a list of campaign speaker ids, the split writer writes an assignment balanced between dev and sealed (5 and 5 for 10 ids). The same seed gives the same assignment. It writes pilot speakers as dev. Run again with more ids, it adds entries and never changes an existing one. It writes UTF-8 without a byte-order mark. The assembler accepts its output. | Run: the writer's self-check shows each of these, and the A3 assembly uses its output. | no | design, "Sealing"; R5-STORE.md, "The speaker-split list" |
| A10 | The live decode is hidden. During a session nothing the recogniser produces reaches the panel, any text in the headset, or any sound. That covers finals, partials, intents, scores, and errors that quote a transcript. Finals go only to the take log. | Agent: an agent that did not write the code judges every path from the recogniser's events in the recorder's sources. | no | design, "Retakes and selection", "Live decode"; "Dynamics and failure modes" (Selection by recognition) |
| A11 | Liveness and a dead mic. Enrollment starts no take until the tap is armed and the input level has moved above the floor. A take whose level stays at the floor is flagged in its record, and the panel warns the operator. The flag is a key beyond the contract's tables, which the assembler accepts and ignores; R5-STORE.md documents it. The warning shows only the level, never what was heard. | Run: the driver's liveness case refuses enrollment on all-zero input, passes on fixture audio, and flags a floor-level take. | no | design, "Session flow" (Enrollment); "Dynamics and failure modes" (A dead or silent mic); `Documentation~/native-bridge.md`, "AAudio on Quest 3" (AAudio's silence on Quest 3) |
| A12 | The three conditions. Quiet: `gameAudio` is null. Post-exertion: a label only, and `gameAudio` is null. Game audio: the scene loops a supplied clip through the headset speakers at the operator's volume. Each take's record holds `gameAudio` with the clip id, its playback start sample and the volume. A game-audio session with no clip supplied does not start. | Run: the driver's condition case writes the three record shapes and refuses game audio without a clip. Agent: the independent reviewer confirms the loop and volume code. | no | design, "Conditions", "Take files and the log" (Game audio) |
| A13 | The in-headset panel. The scene is one immersive scene. The operator sets speaker id, condition and phase on a panel, with controller buttons through the Input System. The speaker presses Done with a button. Keep, or Redo with the four reasons, is chosen on the panel. Nothing outside the headset is needed to run a session. | Agent: an agent that did not write the code judges the scene and its Editor build against this criterion and the ruling. | no | the human's ruling, "In-headset panel (Recommended)" |
| A14 | The steps are written. The README says what the human copies into the host, how the menu item builds the scene and the APK, how to install and run a session, and the adb pull into `<store>/sessions/`. It gives the split writer's command to run before a speaker's first session. R5-STORE.md's run order step 1 names the recorder's device folder. | Agent: the independent reviewer judges that the steps let the human run A15 and the pilot without asking. | no | design, "Where it runs"; R5-STORE.md, "The human's run order" |
| A15 | On a Quest, with the recorder built to device in the host `D:\Workspace\VoXR TestGround`: a short session of at least four prompts, the split and the silence prompts among them, with one Redo, is recorded. Pulled into a scratch store with a `speakers.json` from the split writer, it assembles with exit 0. The WAVs play the speech as captured, with no gap or glitch heard. Both overflow flags are clear on every take. The log holds live finals, and none was shown in the headset. A doff mid-take, and the system menu mid-take, each leave that take logged `interrupted` and the prompt presented again on resume. | Human: the project's Human check, on a Quest headset with the host built to device (mic capture, OnApplicationPause on doff or the system menu). Reported deferred, never claimed. | yes | design, "Where it runs", "Status and open items" (the device build and the sessions are the human's); CLAUDE.md Hold-list |

Done also holds kernel rule 4's Done term.

The full check (`Planning~/host-run/full_check.py --base main`) runs on the landing tree only after the human says the Unity Editor is free, per the standing stop in Scope.

## 5. Open questions

Each is settled by the builder by trying, and recorded in the trail and the landing note.

- The recorder's folder name and location (a `~` folder), and its assembly names.
- How the recorder's session and file-writing code is shaped so the desktop driver runs it with no Unity. Whether the driver feeds audio straight to it, or through the desktop bridge's push mode and tap.
- How the prompt list and the pinned grammar reach the device, so their hashes match the header.
- How the order seed is derived from the speaker.
- The device session folder under the persistent data path, and the pull command.
- The liveness and floor thresholds, provisional.
- The lead's length above 0.5 s. What the game-audio `start` sample counts from; the take's first sample is expected.
- The panel's placement and the button mapping.

None is a product call. No product or taste call remains open; the session UI was ruled.
