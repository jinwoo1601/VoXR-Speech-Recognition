# VoxrSpeechRecogniser

`public class VoxrSpeechRecogniser : MonoBehaviour` -- Namespace: `VoXR`

The core speech recognition MonoBehaviour. Attach to a GameObject, configure via Inspector, subscribe to events.

## One recogniser per process

**Only one `VoxrSpeechRecogniser` may be initialised at a time.** On device the recogniser
is file-scope native state with no per-instance handle in its ABI, so the process has
exactly one bridge and one model no matter how many components reference it.

Ownership is claimed by whichever component initialises it and released when that component
calls `ReleaseNativeResources()` or is destroyed. A second component may exist in the
scene, but until the owner lets go it is **inert**:

- `IsInitialised` and `IsRecognising` report `false` — it initialised nothing, whatever the
  process-wide bridge is doing.
- `InitialiseAsync()`, `SetGrammar()`, and `ResetRecogniser()` reject the call, logging an
  error and firing `OnError` with `AlreadyInitialised` and the owner's GameObject name.
  `Initialise()` and `StartRecognition()` route through `InitialiseAsync()`, so they inherit
  that rejection — under push-to-talk wiring it is reported once per press.
- `StopRecognition()` is a quiet no-op, and `ReleaseNativeResources()` frees only that
  component's own resources, so its `OnDestroy` cannot free the owner's recognizer.

A single recogniser is unaffected — this only engages once a second one exists.

> **Editor note.** The Windows Editor backend (`EditorMicBackend`) is genuinely
> per-instance: it loads its own VOSK model and never touches the native bridge, so two
> recognisers *could* coexist there. The rule is nevertheless enforced uniformly, so that a
> scene which works in the Editor cannot fail on device. Treat the constraint as a property
> of the package, not of the platform you happen to be running on.

**Handing the bridge over:** call `ReleaseNativeResources()` on the outgoing recogniser
before initialising the incoming one. That frees the claim **synchronously**, so the
incoming recogniser can initialise in the same frame. `Object.Destroy()` also frees it —
via `OnDestroy` — but Unity defers destruction to the end of the frame, so a
`Destroy(outgoing); incoming.Initialise();` pair in one frame is rejected. The same applies
to `UnloadSceneAsync`, which completes over several frames while an incoming scene's
`Start()` may already be calling `Initialise()`. Under the default push-to-talk wiring the
next press retries and succeeds, at the cost of the pre-warm; in `Continuous` listening
mode there is no such retry, so prefer the explicit `ReleaseNativeResources()` handover.

## Inspector Fields

| Field | Type | Default | Description |
|-------|------|---------|-------------|
| `modelRelativePath` | `string` | `"vosk-model-small-en-us-0.15"` | Path within StreamingAssets (without `.zip` extension) |
| `endpointerProfile` | [`VoxrEndpointerProfile`](data-types.md#voxrendpointerprofile) | `Automatic` | Endpointer preset written into the extracted model's `conf/model.conf` at each model load. `Automatic` lets the listening mode at load decide: `Responsive` in `Continuous` mode, and with no `VoxrPushToTalkController` driving the recogniser; `ModelDefault` in `PushToTalk`. An explicit preset overrides the mode. Read when a load begins; a change reaches the next load. Each load logs the resolved preset and its values. Serialized only -- there is no public property. See [Endpointer Profile](../endpointer-profile.md) |
| `sampleRate` | `float` | `16000` | VOSK recogniser sample rate in Hz |
| `micGainTargetDb` | `float` | `-18` | AGC target level in dBFS (calibrated for Quest 3). The native [front end](../native-bridge.md#configuration) takes it as AGC2's headroom, `-micGainTargetDb` dB, on device and in the Windows Editor alike. Read once, when the recogniser initialises; a change reaches the next initialisation. A non-finite value falls back to `-18`, and a value above `0` is treated as `0` |

## Events

| Event | Signature | Description |
|-------|-----------|-------------|
| `OnPartialResult` | `Action<string>` | Fired on the main thread with partial transcript text as speech is being recognised |
| `OnFinalResult` | `Action<string>` | Fired on the main thread with final transcript text at utterance boundaries |
| `OnResult` | `Action<VoxrResult>` | Fired with final result including per-word confidence and timing |
| `OnError` | `Action<VoxrBridgeErrorCode, string>` | Fired on the main thread with error code and human-readable description |
| `OnModelReady` | `Action` | Fired when model extraction and initialisation completes |

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `IsInitialised` | `bool` | True after `Initialise()` succeeds, false after `ReleaseNativeResources()`. Always false while another component owns the bridge |
| `IsRecognising` | `bool` | True between `StartRecognition()` and `StopRecognition()`. Always false while another component owns the bridge |
| `IsModelReady` | `bool` | True once model extraction and validation completes |
| `InputLevel` | `float` | Rolling ~300 ms RMS of the audio reaching the recogniser, linear `0..1` -- the same quantity on device and in the Windows Editor. `0` when nothing is being captured or replayed, and always `0` while another component owns the bridge. Safe to poll every frame: allocates nothing, main thread only |

## Methods

| Method | Description |
|--------|-------------|
| `Initialise()` | Extracts model (if needed) and initialises the native bridge. No-op if already initialised. Fire-and-forget async wrapper. |
| `InitialiseAsync()` | `async Task`. Asynchronously initialises the native bridge with model loading. Rejected if another component already owns the bridge. |
| `ReleaseNativeResources()` | Frees this component's own resources unconditionally — the Editor backend, plus its `IsRecognising` and `IsModelReady` state — and drops the bridge claim if it holds it. The process-wide native bridge is destroyed too, *unless* another live component currently owns the claim; with no live owner, a call from a non-owner does destroy the bridge. Safe to call multiple times. |
| `StartRecognition()` | Starts audio capture and recognition. Calls `Initialise()` if needed. Fire-and-forget async wrapper. |
| `StartRecognitionAsync()` | `async Task`. Asynchronously starts recognition with permission handling. |
| `StopRecognition()` | Stops audio capture. Model stays loaded for fast restart, and the gain level the audio front end has learned is kept for the next start. |
| `ResetRecogniser()` | Clears recogniser state without stopping audio, and returns the audio front end to its cold start, discarding the gain level it has learned. |
| `SetGrammar(string grammarJson)` | Sets a VOSK grammar JSON string for constrained recognition. Typically called by `VoxrCommandRecogniser` internally. A grammar that is not a non-empty JSON array of strings is rejected before it reaches the decoder: `OnError` fires with `ModelLoadFailed`, an error naming the fault is logged, and any grammar already in use is left untouched. A well-formed grammar the decoder still fails to build gets the same `ModelLoadFailed` and also leaves the grammar in use untouched. `null` or `""` still means "clear the grammar" and returns the decoder to free dictation. |

### Injection Methods

| Method | Description |
|--------|-------------|
| `InjectResult(string text, VoxrWord[] words)` | Fires `OnFinalResult` and `OnResult` as if VOSK recognised the text. Bypasses native bridge state -- use for Editor testing, replay, and CI. `words` is optional. |
| `InjectPartialResult(string text)` | Fires `OnPartialResult` as if VOSK produced the partial text. |
| `CreateSimulatedWords(string text, float confidence)` | **Static.** Generates `VoxrWord[]` from text with uniform confidence and sequential timing. Useful for threshold testing via injection. Default confidence is `1.0f`. |

## Usage

For full setup and lifecycle examples, see the [Getting Started](../getting-started.md) guide.

## See Also

- [Getting Started](../getting-started.md) -- setup walkthrough and first recognition
- [Push-to-Talk](../push-to-talk.md) -- start/stop lifecycle pattern
- [Endpointer Profile](../endpointer-profile.md) -- the presets, the load-time overlay on `conf/model.conf`, and its log line
- [Editor Testing](../editor-testing.md) -- injection workflows
- [Voice Check sample](../../Samples~/VoiceCheck/README.md) -- a live `InputLevel` meter and a first-run microphone check
- [VoxrCommandRecogniser](command-recogniser.md) -- command parsing layer
- [Data Types](data-types.md) -- `VoxrResult`, `VoxrWord`, `VoxrEndpointerProfile`
- [Error Codes](error-codes.md) -- `VoxrBridgeErrorCode` values
