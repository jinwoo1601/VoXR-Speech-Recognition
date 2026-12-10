# r5-tap device probe (A13)

This probe is for the Quest check, the human's A13. It arms the bridge's tap during a live capture session with the recogniser running, keeps it armed for 20 s, and writes what it drained. It is not part of the package: Unity does not import `Planning~/`. It reaches the internal tap through `BridgeNative`, by the Runtime's `InternalsVisibleTo("Jinwoo1601.VoXR.TapProbe")`.

## What is here

- `VoxrTapProbe/` is the folder to copy into the host.
  - `VoxrTapProbe.cs` and `Jinwoo1601.VoXR.TapProbe.asmdef` are the probe and its assembly.
  - `Editor/VoxrTapProbeBuild.cs` and its asmdef build the scene and the APK.
- `compile/` is the out-of-band compile (A12). From the tree root: `dotnet build "Planning~/features/r5-tap/probe/compile/TapProbe.Editor.csproj" --artifacts-path .scratch/tap-probe-compile`. It builds the Runtime, the probe and its Editor script as three assemblies, as Unity does, against binding 3's reference set.

## Steps

1. **Point the host at a tree that has the tap.** The host `D:\Workspace\VoXR TestGround` must reference a checkout whose `Runtime/` holds this change: its `Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so` and the `InternalsVisibleTo` line in `Runtime/AssemblyInfo.cs`. Before the merge, that is this tree. In the host's `Packages/manifest.json`, change
   `"com.jinwoo1601.voxr": "file:D:/Workspace/VoXR-Speech-Recognition",`
   to
   `"com.jinwoo1601.voxr": "file:D:/Workspace/VoXR-Speech-Recognition/.claude/worktrees/r5-tap",`
   with the Editor closed. After the merge, the main checkout at `main` has the tap and the line stays as it is.
2. **Copy the probe in.** Copy `Planning~/features/r5-tap/probe/VoxrTapProbe/` to `D:\Workspace\VoXR TestGround\Assets\VoxrTapProbe\`, keeping the folder's name and its `Editor/` subfolder. Unity writes the `.meta` files on import. `Assets/StreamingAssets/vosk-model-small-en-us-0.15.zip` is already in the host. The probe's recogniser loads that model by its default path.
3. **Build to device.** In the host's Editor, choose **VoXR > Testing > Build Tap Probe APK**. It writes `Assets/VoxrTapProbe/TapProbe.unity`, a scene with one GameObject holding a `VoxrSpeechRecogniser` and the probe. It sets Android, IL2CPP and ARM64, and writes `Builds/TapProbe.apk` as a development build. On success the Console prints `[TapProbeBuild] SUCCESS`, the application identifier, and the pull command. Headless, the same build is `-executeMethod VoxrTapProbeBuild.BuildAndroid`, which exits the Editor with the build's status.
4. **Install and run.** With the Quest connected, run from `D:\Workspace\VoXR TestGround` in Git Bash:
   `"/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe" install -r Builds/TapProbe.apk`
   Then launch the app from the headset's library (Unknown Sources) and grant the microphone permission. Keep the headset on, because a doff pauses the app.
5. **Speak.** About 1 s after recognition starts, the probe logs `[TapProbe] ARMED for 20 s: speak now`. Speak a few phrases with pauses for the 20 s span. Then it logs `DISARMED` and `[TapProbe] DONE wrote <path>`. To follow it live: `"/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe" logcat -s "Unity:*"`.
6. **Pull.** The files are under the app's persistent data path, in `voxr-tap-probe/`, as `<UTC stamp>.wav` and `<UTC stamp>.json`. With the identifier the build printed (the host has it as `com.UnityTestRunner.UnityTestRunner` today):
   `MSYS_NO_PATHCONV=1 "/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe" pull /sdcard/Android/data/com.UnityTestRunner.UnityTestRunner/files/voxr-tap-probe/ .`

## What it writes

- The WAV is 48 kHz, mono, 32-bit IEEE float. These are the drained samples exactly, with no quantisation. They are the pre-DSP audio the recogniser read.
- The JSON holds the following fields:
  - `outcome`: `done`, or why the probe gave up.
  - `sampleCount`, `armedSeconds` and `samplesPerSecond`: the drained count over the armed time, which reads close to 48000 when capture had no gap.
  - `tapOverflowed` and `ringOverflowed`: both overflow flags.
  - `finals`: the recogniser's live finals during the span, with their seconds from the arm.
  - `deviceModel`, `startedUtc` and `wavFile`.

## What A13 asks of it

- The WAV plays the speaker's speech as captured, with no gap or glitch heard.
- `tapOverflowed` and `ringOverflowed` are both `false`.
- `finals` holds what was said, which shows recognition ran during the tap.

When the check is done, delete `Assets/VoxrTapProbe/` and `Builds/TapProbe.apk` from the host, and set the manifest line from step 1 back to `file:D:/Workspace/VoXR-Speech-Recognition`. Then open the host in the Editor once, so Unity rewrites `Packages/packages-lock.json` to the hub's path too. `host_run.py` refuses a host whose manifest or lock file does not name the hub. Step 3 also leaves the host's active build target on Android, with the IL2CPP backend and ARM64, where it found them otherwise.
