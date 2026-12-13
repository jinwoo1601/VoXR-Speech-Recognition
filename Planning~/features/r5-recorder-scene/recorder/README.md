# R5 recorder

The R5 recorder is a Quest scene that prompts the pilot's phrases and records each take as the headset's own capture: 48 kHz mono, pre-DSP, read from the bridge's tap. Each session becomes one folder that `Tests~/Fixtures/assemble.py` reads, laid out as `Tests~/Fixtures/R5-STORE.md` sets. Unity does not import this folder. For a device build you copy it into the host project `D:\Workspace\VoXR TestGround`. The recorder reaches the internal tap through the Runtime's `InternalsVisibleTo("Jinwoo1601.VoXR.R5Recorder")`.

## What is here

- `R5Recorder/` is the folder you copy into the host. It holds three assemblies.
  - `Core/` holds the session, the take files and the log. It is plain C# with no Unity reference, so the desktop driver runs the same code.
  - The top level holds the scene's components: the app, the panel, the controller buttons and the tap.
  - `Editor/R5RecorderBuild.cs` builds the scene and the APK.
- `compile/` compiles the four assemblies without Unity (criterion A1).
- `driver/` runs Core through whole sessions on the desktop. `bash Planning~/features/r5-recorder-scene/prove.sh` runs it with every other Run proof.

## Before a speaker's first session

Write the speaker's side into the store's split list. Do this before their first take, so nobody picks a side after hearing them. From the package repo's root in Git Bash:

```bash
py Tests~/Fixtures/speakers.py D:/Workspace/VoXR-R5-store --seed 20261214 --pilot S01 S02
py Tests~/Fixtures/speakers.py D:/Workspace/VoXR-R5-store --campaign S03 S04 S05 S06 S07 S08 S09 S10 S11 S12
```

Pilot speakers are written dev. Campaign speakers are split dev and sealed from the seed, half and half. Choose the seed once. The file keeps it, so later runs can leave `--seed` out. A later run adds new speakers and never changes an entry that is already there.

## Build to device

1. **Point the host at a tree that has the recorder's grant.** The host's `Packages/manifest.json` names the package as `"com.jinwoo1601.voxr": "file:D:/Workspace/VoXR-Speech-Recognition"`. After this work merges, the main checkout has the `InternalsVisibleTo` line, and the manifest stays as it is. Before the merge, with the Editor closed, change it to `"com.jinwoo1601.voxr": "file:D:/Workspace/VoXR-Speech-Recognition/.claude/worktrees/r5-recorder-scene",` and set it back afterwards (see the end of this page).
2. **Copy the recorder in.** Copy `Planning~/features/r5-recorder-scene/recorder/R5Recorder/` to `D:\Workspace\VoXR TestGround\Assets\R5Recorder\`. Keep the folder's name and its `Core/` and `Editor/` subfolders. Unity writes the `.meta` files on import.
3. **For the game-audio condition only, add the clip.** Put one audio file at `Assets/R5Recorder/GameAudio/<clip id>.wav` (or `.ogg`). The clip id in each take's record is the file name without its extension. A build with no clip there refuses a game-audio session on the panel. The pilot is quiet only, so skip this step for the pilot.
4. **Check the XR setup.** The host's Android target must run OpenXR with the Meta Quest feature. It does today. If the build says Android has no XR loader, choose **VoXR > Tier D > Configure Android XR** once, then build again. The build turns on the Oculus Touch controller profile for Android itself when it is off, and says so in the Console. Without that profile, no controller button reaches the app.
5. **Build.** In the host's Editor, choose **VoXR > R5 > Build Recorder APK**. The build writes the scene `Assets/R5Recorder/R5Recorder.unity`. It embeds the prompt list `Tests~/Fixtures/prompts-pilot.json` and the pinned grammar from `NativeBridge~/harness/expectations.json` in that scene, with their SHA-256s. It sets Android, IL2CPP and ARM64, and writes `Builds/R5Recorder.apk`. On success the Console prints `[R5RecorderBuild] SUCCESS`, the application identifier and the pull command. Headless, the same build is `-executeMethod R5RecorderBuild.BuildAndroid`, which exits the Editor with the build's status.
6. **Install.** With the Quest connected, run from `D:\Workspace\VoXR TestGround` in Git Bash:
   `"/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe" install -r Builds/R5Recorder.apk`

## Run a session

Launch the app from the headset's library (Unknown Sources) and grant the microphone permission. The panel floats about 1 m ahead. Press X to bring it back in front of you.

| Button | What it does |
|---|---|
| Right stick up and down | Moves between fields, or between redo reasons. |
| Right stick left and right | Changes the selected field's value. |
| A | Confirms: start the session, begin a take, or Keep. |
| B | Redo, which opens the four reasons. On the reason list, B goes back. |
| Right trigger | Done. The speaker presses it after speaking. |
| Y, twice | Ends the session. It works only between takes. |
| X | Puts the panel back in front of you. |

1. **Setup.** The operator sets the speaker id, the condition, the phase (pilot or campaign) and the session number. For game audio the operator also sets the volume. The panel proposes the next session number free on the headset. Raise it if the store already holds that session id, because a pull into an existing session folder would mix two sessions. Press A.
2. **Liveness.** The speaker says a few words. The panel shows the input level, and the session starts only once the level has moved above the floor. If the level stays at the floor, the mic is dead or silent. Take the headset off and on, or restart the app.
3. **Takes.** Press A to begin a take. The prompt shows dimmed with "Get ready" for at least half a second. Then "Speak now" shows. The speaker says the phrase and presses the trigger, and the recorder keeps one more second. A split prompt shows its two lines with a pause cue between them. The speaker pauses there as long as feels natural, since nothing enforces a gap. The silence prompt shows "Stay silent" and ends by itself after 3 s, with no trigger press.
4. **Keep or Redo.** The operator says which, and the speaker presses A for Keep. For a redo, the speaker presses B, picks the operator's reason on the list (misread, cough or noise, spoke before cue, interrupted) and presses A. A redone prompt comes back at once. Every take is kept on the headset, the redone ones too.
5. **Warnings.** If capture overflowed during a take, the review says the take is invalid, and the prompt comes back after Keep or Redo. A tap overflow ends the take at once, so the review can come before the tail. If a take's level stayed at the floor, the review shows that level. Check the mic before going on. The panel never shows what the recogniser heard.
6. **Taking the headset off, or the system menu, during a take** cuts the take. The recorder keeps the cut take as a redo with the reason "interrupted", and the prompt comes back when the app resumes. During the Keep or Redo choice, nothing is lost, and the choice waits.
7. **End.** The session ends by itself after the last prompt, or when the operator presses Y twice between takes. Prompts left without a kept take show up as `missing:` lines when you assemble.

## Pull into the store

Pull every session before you uninstall the app. Uninstalling deletes the app's files on the headset, and the sessions with them. The host's other builds, such as the tap probe, share the recorder's identifier. If installing one of them needs an uninstall first, pull the sessions before that.

Each session is a folder `r5-sessions/<session>/` under the app's persistent data path. With the identifier the build printed (the host has `com.UnityTestRunner.UnityTestRunner` today), pull each new session into the store's `sessions/` folder:

```bash
MSYS_NO_PATHCONV=1 "/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe" pull /sdcard/Android/data/com.UnityTestRunner.UnityTestRunner/files/r5-sessions/S01-quiet-1 D:/Workspace/VoXR-R5-store/sessions/
```

Then follow `Tests~/Fixtures/R5-STORE.md`, "The human's run order", from step 2. The command `sha256sum -c sha256.txt`, run inside a pulled session folder, checks that every take arrived intact.

## The on-device check (A15)

Record a short session of at least four prompts, with the split and the silence prompt among them, and one Redo. Take the headset off once during a take, and open the system menu once during another. Pull the session into a scratch store, write its `speakers.json` with the split writer, and run `py Tests~/Fixtures/assemble.py <scratch store>`. It should exit 0. Listen to the WAVs for gaps or glitches. Check that both overflow flags are `false` in every take record of `log.jsonl`. Check that the records hold live finals, that the two cut takes are `redo` / `interrupted`, and that their prompts came back.

When you are done, delete `Assets/R5Recorder/` and `Builds/R5Recorder.apk` from the host if you do not need them. If step 1 changed the manifest line, set it back to `file:D:/Workspace/VoXR-Speech-Recognition` and open the host in the Editor once, so Unity rewrites `Packages/packages-lock.json` too. `host_run.py` refuses a host whose manifest or lock file does not name the hub. The build also leaves the host's active build target on Android, with IL2CPP and ARM64.
