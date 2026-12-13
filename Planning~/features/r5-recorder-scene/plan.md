# r5-recorder-scene build plan

The builder's plan under the locked `requirements.md`. It settles the requirements' open questions (section 5) and fixes the data shape the code is written from. Where this plan and the requirements differ, the requirements win.

## Where it lives

Everything is under `Planning~/features/r5-recorder-scene/recorder/`, a `~` folder Unity never imports, beside the r5-tap probe's precedent.

```
recorder/
  R5Recorder/                         copied into the host as Assets/R5Recorder/
    Core/
      Jinwoo1601.VoXR.R5Recorder.Core.asmdef   noEngineReferences: true, no references
      *.cs                                     plain C#, no UnityEngine, no VoXR Runtime
    Jinwoo1601.VoXR.R5Recorder.asmdef          refs Runtime, Core, Unity.InputSystem, UnityEngine.UI
    *.cs                                       the scene's MonoBehaviours: app, panel, controls, tap
    Editor/
      Jinwoo1601.VoXR.R5Recorder.Editor.asmdef
      R5RecorderBuild.cs                       menu VoXR/R5/Build Recorder APK; -executeMethod R5RecorderBuild.BuildAndroid
  compile/                            the out-of-band compile (A1), modelled on r5-tap/probe/compile
  driver/                             the desktop driver: a .NET console app compiling Core/*.cs unedited
  README.md                           the human's steps (A14)
Tests~/Fixtures/speakers.py           the seeded speaker-split writer and its --self-check (A9)
Planning~/features/r5-recorder-scene/prove.sh   every Run proof, PASS or FAIL per criterion
```

Assemblies: `Jinwoo1601.VoXR.R5Recorder.Core`, `Jinwoo1601.VoXR.R5Recorder`, `Jinwoo1601.VoXR.R5Recorder.Editor`. Only the second needs internals (`BridgeNative`'s tap); `Runtime/AssemblyInfo.cs` gains `[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.R5Recorder")]` with a one-line comment, as for the probe.

Why a Core assembly: the session and file-writing code must run in the desktop driver with no Unity (A3). Core references nothing, so the driver compiles the very same files.

## The data shape

The session is a state machine in Core, and the Unity side is a thin adapter that feeds it samples and button presses and renders a view it returns.

- `PromptList`: parsed from the prompt-list file's bytes with CRLF replaced by LF; `Sha256` is of those bytes (equals the assembler's `promptsSha256`). Each `Prompt` is `{ Id, Kind: Phrase | Split | Silence, Text, Segments, SilenceSeconds }`; exactly one of text, segments, silenceSeconds.
- `PinnedGrammar`: the `grammar` array of `NativeBridge~/harness/expectations.json`. `JsonText` is the text passed to the bridge, written as Python's `json.dumps` writes a list of strings (`["[unk]", "a", ...]`, `", "` between entries, non-ASCII as `\uXXXX`), so it equals the assembler's own `sha256(json.dumps(grammar))`. `Sha256` is of that text's UTF-8 bytes.
- `PromptOrder`: `SeedFor(speaker)` is FNV-1a 32 over the UTF-8 of `"r5-order:" + speaker`, masked to a non-negative int. The order is a Fisher-Yates shuffle of the list driven by a self-contained SplitMix64 seeded with the seed, never `System.Random`, so desktop and IL2CPP agree.
- `PromptQueue`: walks the order once. After a take, the same prompt is presented again when the take was a redo or carries either overflow flag; otherwise the queue moves on. It is finished past the last prompt. The operator ends a session only between takes; prompts left without an ok take are the assembler's `missing:` lines.
- `TakeCapture`, one take: `Append(samples)`; the cue is due once at least 24000 samples are in, and `MarkCue()` sets `cue` to the count at that moment (the adapter calls it when it shows the cue). `PressDone()` sets `done` to the count (only after the cue). A silence prompt sets `done = cue + silenceSeconds × 48000` at the cue and needs no press. The take is complete once `done + 48000` samples are in, and is trimmed to exactly that. `Cut()` ends it early (see Interrupted).
- `TakeEncoder`: the 16-bit WAV (RIFF, `fmt ` PCM 1 ch 48000 Hz 16-bit, `data`): each sample clamped to ±1.0 and counted when clamped (NaN counts and writes 0), then `Math.Round(x × 32767, MidpointRounding.ToEven)`, as Python's `round`.
- `Levels`: 10 ms frames (480 samples), RMS in dBFS. Provisional thresholds: `FloorDb = -80` and `LiveDb = -60`.
- `Liveness`: passes once 10 frames (100 ms) have been above `LiveDb` while the tap is armed; all-zero input never passes.
- `SessionWriter`: creates the session folder, writes the header line, and per take writes the WAV with `FileMode.CreateNew` (never overwrites), appends its line to `sha256.txt`, then appends the record line to `log.jsonl`, flushing each. UTF-8 without BOM, LF.
- `RecorderSession`: owns the header, the queue, the per-prompt take counter, the capture, and the pending review. States: `Ready → Lead → Speaking → Tail → Review → Ready ... → Finished`. Inputs: `BeginTake()`, `Feed(span)`, `MarkCue()`, `PressDone()`, `SetCaptureFlags(tap, ring)`, `SetGameAudio(mark)`, `Keep()`, `Redo(reason)`, `Interrupt()`, `End()`, `AddFinal(text)`. It exposes a `View` for the panel: state, prompt display (id, kind, lines), prompt n of N, take number, level dBFS, warnings (overflow, floor). The view has no field that can carry recogniser text; finals are write-only into the pending take's record. That is what makes A10 structural.
- Take numbers count from 1 per prompt per session; the file name is `<session>_<prompt>_t<take>.wav`.

### Files are written at the operator's decision

A take's samples stay in memory through the review (a take is about 10 s, under 2 MB). Keep or Redo writes the WAV, then its sha line, then its record with that status, in that order, in one step. So a WAV never sits on disk without its record for longer than that step, and a session folder is a valid store at every moment between takes.

### Interrupted

The app pausing (`OnApplicationPause(true)`) or losing focus (`OnApplicationFocus(false)`, the Quest system menu) during Lead, Speaking or Tail cuts the take: a final drain, `Cut()`, and the take is written at once as `redo` / `interrupted`, with an extra record key `cut`, the sample count at the cut. `done` is the cut (or the press, when the cut came in the tail) and `samples` is the cut; when the cut came before the cue, `cue` is `cut − 1`, because no cue was shown. A cut with fewer than 2 samples writes nothing, since there is no audio. On resume the same prompt is presented again. A pause during the review keeps the pending take; the review resumes.

### Extra record keys

`atFloor` (boolean): the take's loudest 10 ms frame stayed below `FloorDb`, a dead or silent mic; the panel then shows the level, never what was heard. `cut` (integer or null). The assembler accepts and ignores both; R5-STORE.md documents them.

### Conditions

`quiet` and `post-exertion` write `gameAudio: null`. `game-audio` needs a supplied clip, or the session does not start. The clip loops through the headset speakers on an `AudioSource` (2D) at the operator's volume (0 to 1, steps of 0.1). At each take's start the adapter restarts the clip from its first sample and records `start` as the take's sample count at that moment, so `start` counts from the take's first sample (output latency excluded). The record holds `{"clip": <id>, "start": n, "volume": v}`; the clip id is the clip asset's file name stem.

### Header values on the device

`device` is `SystemInfo.deviceModel`, `os` is `SystemInfo.operatingSystem`, `package` is the package version read at build time, `recorder` is `r5-recorder 1`, `libvosk` is `arm64-v8a libvosk.so sha256:<hex>` of the `.so` the build shipped, computed at build time, because the device exposes no version. `started` is UTC with a `Z`. `seed` is `PromptOrder.SeedFor(speaker)`.

## How the prompt list and grammar reach the device

The Editor build reads `Tests~/Fixtures/prompts-pilot.json` and `NativeBridge~/harness/expectations.json` from the package's resolved path, builds the LF prompt text and the grammar text with Core, and serialises both into the scene's app component together with their SHA-256s. At start the device recomputes both hashes from the embedded text and refuses to run on a mismatch, so a serialisation change cannot pass silently.

## Device folder and pull

Sessions are written to `<persistentDataPath>/r5-sessions/<session>/`. The setup panel proposes the next free `<n>` on the device for the speaker and condition, and the operator can raise it, so a store that already holds that id is not overwritten by a pull. Pull: `adb pull /sdcard/Android/data/<application id>/files/r5-sessions/<session> <store>/sessions/`.

## The scene and the panel

One immersive OpenXR scene: a camera with the Input System's `TrackedPoseDriver` on the head pose, and one world-space canvas with legacy `UnityEngine.UI.Text` (the built-in `LegacyRuntime.ttf`), placed 1 m ahead of the head at start and on recenter. Buttons are Input System actions on generic XR controller paths, which the host's Oculus Touch profile drives:

| Button | Action |
|---|---|
| Right stick up and down | move between fields or reasons |
| Right stick left and right | change the field's value |
| A (right primary) | confirm: start, begin a take, Keep |
| B (right secondary) | Redo, which opens the four reasons; back |
| Right trigger | Done (the speaker) |
| Y (left secondary), twice | end the session, between takes only |
| X (left primary) | recenter the panel |

Screens: Setup (speaker id, condition, phase, session n, game volume), Enrollment (liveness with a level meter), Ready, the take (Lead: the prompt dimmed and "Get ready"; Speaking: "Speak now", the prompt, or two lines with a pause cue for the split prompt, or "Stay silent"; Tail: "Hold still"), Review (Keep or Redo, with the overflow and floor warnings), Finished.

Recognition runs for the whole app: initialise, set the pinned grammar, start. `OnFinalResult` feeds `RecorderSession.AddFinal` and nothing else. `OnError` writes its code to the panel and its message to the log only. `OnPartialResult` and `OnResult` are not subscribed.

## The split writer

`py Tests~/Fixtures/speakers.py <store> --seed <n> [--pilot S01 ...] [--campaign S03 ...]` writes or extends `<store>/speakers.json`. Pilot ids are written `dev`. New campaign ids are sorted, shuffled by a `random.Random` seeded with the seed and the batch, and alternately assigned, starting with the side that holds fewer entries, so 10 new ids give 5 and 5. An existing entry is never changed. A file with a different seed is refused. `--self-check` proves A9 under `.scratch/`.

## Throughput checkpoint

- Blocking first steps: Core's types and the writer, since the driver and the Unity adapter both call them.
- Independent workstreams: the recorder (Core, driver, Unity adapter, Editor build, compile) is one code-coupled owner; the split writer is disjoint Python; the README and R5-STORE.md follow both.
- Shared mutable state: `Runtime/AssemblyInfo.cs` (one line, the recorder owner) and `R5-STORE.md` (the lead, after both land); no other file is shared.
- Smallest safe decomposition: two delegates in parallel, the recorder owner and the split-writer owner; the Unity adapter is not split from Core because it must track Core's API exactly.
