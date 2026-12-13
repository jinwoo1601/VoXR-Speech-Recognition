# The R5 store and its corpus manifest

The R5 recorder (`r5-recorder-scene`) writes takes into a private store, and `Tests~/Fixtures/assemble.py` turns that store into a corpus manifest that the desktop harness, the audio bench and the joined rig replay. This page is the store's file contract: what the recorder writes and the assembler reads. A writer that follows it needs nothing from the assembler's code. Sources: the locked design `Planning~/design-docs/r5-recorder/design.md` and its adr-0015 (private store), adr-0016 (tap) and adr-0018 (pinned detector).

The store is a plain local folder outside every repo, `D:\Workspace\VoXR-R5-store` on the human's machine. No take is ever committed to the public repo.

## Store layout

```
<store>/
  speakers.json              the speaker-split list
  review.json                the review file (absent until a person reviews a take)
  sessions/
    <session>/
      log.jsonl              the session log: one header record, then one record per take
      sha256.txt             the SHA-256 list of the session's take files
      <session>_<prompt>_t<take>.wav
  corpus/                    the assembler's default output; nothing reads it as input
```

- `<session>` is the session id, `<speaker>-<condition>-<n>`, such as `S01-quiet-1`. `<n>` counts that speaker's sessions in that condition from 1. The folder's name is the id.
- `<speaker>` is a pseudonymous id, `S` and two or more digits (`S01`, `S02`).
- `<condition>` is `quiet`, `game-audio` or `post-exertion`.
- `<prompt>` is a prompt id from the prompt list (below).
- `<take>` counts the takes of one prompt in one session from 1, in the order they were recorded.
- A take file's name is fixed by those three, so every take in the store has a unique basename. The harness and the rig name a case by its basename.
- The assembler reads only `speakers.json`, `review.json` and `sessions/`. Every other file in the store root is ignored.

## Take files

A take file is a WAV, 48 kHz, mono, 16-bit PCM, little-endian, with a plain `fmt ` and `data` chunk. The device captures float; the recorder clamps each sample to ±1.0, counts the samples it clamped, and writes `round(x * 32767)`.

A take is laid out as: a lead of at least 0.5 s before the speak cue, the speech, the done press, and a tail of 1.0 s after the press. The silence prompt's take is the lead, a fixed window of `silenceSeconds` from the cue (its done index is `cue + silenceSeconds × 48000`, set by the recorder), and the same 1.0 s tail.

A take file is never edited, renamed or deleted once written, whatever its status.

## The session log, `log.jsonl`

JSON Lines, UTF-8 without a byte-order mark, LF line ends, one JSON object per line. Every JSON and text file in the store is UTF-8 without a byte-order mark; the assembler refuses one that starts with a BOM as invalid (in C#, write with `new UTF8Encoding(false)`, not `Encoding.UTF8`). The recorder writes the header when the session starts and appends one take record as each take ends, flushing each line, so a session cut short still has a readable log.

### The header, the first line

| Key | Type | Meaning |
|---|---|---|
| `kind` | `"header"` | |
| `schema` | `1` | This contract's version. |
| `session` | string | The session id; equals the folder name. |
| `speaker` | string | The speaker id. |
| `condition` | string | `quiet`, `game-audio` or `post-exertion`. |
| `phase` | string | `pilot` or `campaign`. |
| `started` | string | The session's start, UTC, ISO 8601 (`2026-12-14T10:05:00Z`). |
| `device` | string | The device model, such as `Quest 3`. |
| `os` | string | The OS build. |
| `package` | string | The VoXR package version. |
| `recorder` | string | The recorder's version. |
| `libvosk` | string | The device's libvosk build, such as `0.3.45 arm64-v8a`. |
| `capture` | object | `{"sampleRate": 48000, "channels": 1, "format": "pcm16", "leadSeconds": 0.5, "tailSeconds": 1.0}`. |
| `grammarSha256` | string | SHA-256, lowercase hex, of the grammar the live decode ran, as the JSON text passed to the bridge. |
| `promptsSha256` | string | SHA-256, lowercase hex, of the prompt-list file's bytes with every CRLF replaced by LF. |
| `seed` | integer | The seed of this speaker's prompt order. |

### A take record, each later line

| Key | Type | Meaning |
|---|---|---|
| `kind` | `"take"` | |
| `prompt` | string | The prompt id. |
| `take` | integer | The take number, from 1. |
| `status` | string | `ok`, or `redo` when the operator redid it. |
| `reason` | string or null | With `redo`, one of `misread`, `cough-or-noise`, `spoke-before-cue`, `interrupted`; with `ok`, null. |
| `file` | string | The take file's name, `<session>_<prompt>_t<take>.wav`. |
| `samples` | integer | The take's length in samples. |
| `clipped` | integer | The samples clamped to ±1.0. |
| `tapOverflow` | boolean | The tap overflowed during the take (adr-0016). |
| `ringOverflow` | boolean | The ring buffer overflowed during the take (adr-0016). |
| `cue` | integer | The sample index at which the speak cue showed. |
| `done` | integer | The sample index of the done press. `0 < cue < done <= samples`. |
| `finals` | array of strings | The live decode's final transcripts during the take, raw bridge text, in order; hidden from the speaker. |
| `gameAudio` | object or null | For `game-audio`: `{"clip": "<clip id>", "start": <playback start sample>, "volume": <0..1>}`; otherwise null. |

A take with either overflow flag is invalid: the assembler never chooses it, whatever its status.

The recorder writes two keys beyond this table. The assembler accepts and ignores them.

| Key | Type | Meaning |
|---|---|---|
| `atFloor` | boolean | The take's loudest 10 ms frame stayed below the recorder's floor, -100 dBFS: a dead or silent mic. The recorder warns the operator with the level only. |
| `cut` | integer or null | The sample count at which the take was cut short; null for a take that ran to its end. The app pausing or losing focus cuts a take, which is written at once as `redo` with reason `interrupted`. A tap overflow before the take's end cuts it too, because the tap then takes no more samples: the take goes to review like any other, flagged `tapOverflow`, and is written as the operator keeps or redoes it. A take whose end the tap still held when it overflowed runs to its end, so it is flagged `tapOverflow` with `cut` null. Either way, a cut with fewer than 2 samples captured has no audio and writes nothing, and the prompt is presented again. Its `samples` and `done` are the cut, or `done` is the press when the cut came in the tail; when the cut came at or before the cue, no sample follows a cue and `cue` is `done - 1`. |

## The SHA-256 list, `sha256.txt`

One line per take file in the session folder, `<64 lowercase hex digits><two spaces><file name>`, LF line ends, as `sha256sum` writes it. The recorder appends a take's line as soon as its WAV is closed, before its log record, so the list is written on the device and checks the files across the pull too. `sha256sum -c sha256.txt` run inside a session folder checks it by hand.

## The speaker-split list, `speakers.json`

```json
{ "seed": 20261214, "speakers": { "S01": "dev", "S02": "sealed" } }
```

Written once, from a seeded assignment, before the first campaign session, and only extended after that; `seed` is that assignment's seed. Each speaker in the store needs an entry, `dev` or `sealed`, written at enrollment before the speaker's first take, so no one picks a speaker's side after hearing them. A speaker with any `pilot` session is dev in every case, whatever the entry says, because the pilot is looked at. `Tests~/Fixtures/speakers.py` writes and extends the list (run order, step 1); `--self-check` proves it.

## The review file, `review.json`

```json
{ "reviews": [
  { "file": "S01-quiet-1_cease_fire_t2.wav", "speech": [ { "start": 24480, "end": 47520 } ], "note": "breath after the phrase" }
] }
```

Written by the person who reviews the takes the assembler flags. Each entry names a take file and gives its speech bounds, in samples, in the manifest's `speech` shape; `note` is optional. A reviewed bound replaces the detector's and marks the case reviewed. A reviewed bound stays when a detector parameter changes: it is a person's mark on the audio, not the detector's output. An entry naming a file not in the store refuses the store; an entry for a take that is not chosen is kept and reported, not used.

## The prompt list

`Tests~/Fixtures/prompts-pilot.json` holds the pilot's 16 prompts, each keyed by the file stem of the TTS case it pairs with in `Tests~/Fixtures/audio/manifest.json`, so human and TTS takes are paired on identical text.

```json
{ "name": "r5-pilot", "prompts": [
  { "id": "cease_fire", "text": "cease fire", "expectedIntent": "cease_fire", "expectedSlots": [], "expectedTranscript": "cease fire" },
  { "id": "split_close_distance_safe_range_target_hotel_one", "segments": [ "close distance safe range", "target hotel one" ], "expectedIntent": "set_distance_named", "expectedSlots": [ ... ], "expectedTranscript": "" },
  { "id": "silence_negative", "silenceSeconds": 3.0, "expectedIntent": "", "expectedSlots": [], "expectedTranscript": "" }
] }
```

Each prompt has one of `text` (a phrase, shown as one line), `segments` (the split prompt, shown as two lines with a pause cue between them) or `silenceSeconds` (the silence prompt, shown as "stay silent"). `py Tests~/Fixtures/assemble.py --check-prompts` checks the list against the fixture manifest.

## What the assembler checks

It refuses the store, exits 2, names the file and writes nothing when:

- `sessions/` holds anything but session folders, such as a WAV pulled flat beside them, or a WAV sits in a subfolder of a session folder;
- a WAV in a session folder is not in that session's log, a logged WAV is missing, or a WAV is logged twice;
- a take file's SHA-256 differs from its line in `sha256.txt`, a take file has no line there, or a line names a file not in the folder;
- a WAV's sample count differs from its record's `samples`;
- a WAV is not 48 kHz mono 16-bit PCM;
- a session's `promptsSha256` differs from the prompt list's;
- a log line is not valid JSON, lacks a key of its record, or breaks a rule in the tables above (`capture` must be exactly the object the header table shows); a key the tables do not name is accepted and ignored;
- a speaker has no entry in `speakers.json`;
- a review entry names a file not in the store, names a file twice, carries a key other than `file`, `speech` and `note`, or gives spans that are not ascending inside the take.

## Chosen takes

For each (speaker, condition, prompt), the chosen take is the newest take with status `ok` and neither overflow flag; newest means the latest session `started`, then the highest take number. A (speaker, condition, prompt) with no such take has no case; the assembler prints it as `missing: <speaker> <condition> <prompt>` and never fills it.

## Speech bounds: the pinned detector

The detector (adr-0018) reads each chosen take in 10 ms frames (480 samples) and takes each frame's RMS level in dBFS. The noise floor is a low percentile of the frames before the cue. A frame is active when it is at least `thresholdDb` above the floor; active runs closer than `minGapMs` join into one burst, and bursts shorter than `minBurstMs` are dropped. Each burst is one `speech` span, from its first frame's first sample to one past its last frame's last sample. Its name and every parameter are written into the manifest's `detector` key; `assemble.py` holds the pinned values.

It flags a take, printing `flag: <file>: <reason>: <detail>`, when:

- `low-margin`: the loudest active frame is less than `marginDb` above the floor;
- `bursts`: the burst count differs from the prompt's (one for a phrase, two for the split prompt, none for the silence prompt);
- `before-cue`: a burst starts before the cue;
- `touches-end`: a burst reaches the take's end.

A flagged take needs a person's review: listen to it, and write its bounds into `review.json`. A detector parameter is changed only by editing its pinned value in `assemble.py`, a recorded change; `--detector-set name=value` tries a value for one run. Either way the assembler prints each changed parameter with its old and new value and the count of bounds that moved, against the manifest already in the output folder, and regenerates every unreviewed bound.

## The corpus manifest

The assembler writes `<out>/manifest.json` (default `<out>` is `<store>/corpus`), regenerated from the store on every run and never hand-edited: two runs on the same store write identical bytes. It has the fixture manifest's shape, read by `JoinedInput.ReadManifest`, plus these keys.

Top level:

- `voice`: `human: ` and the speaker ids, comma-separated, such as `human: S01, S02`.
- `provenance`: one string of four fields joined by `; `: `human`, the devices, the phases, and `recorded <first date> to <last date>`, such as `human; Quest 3; pilot, campaign; recorded 2026-12-14 to 2026-12-15`.
- `detector`: `{"name": "<detector name>", "params": {<every parameter>}}`.
- `cases`: one per chosen take, ordered by speaker, condition, then prompt-list order.

Each case:

| Key | Value |
|---|---|
| `file` | The take's path from the store root, `sessions/<session>/<file>`. |
| `category` | The paired TTS case's. |
| `phrase` or `segments` | The prompt's `text` or `segments`; neither for the silence prompt. |
| `peak` | The take's largest sample magnitude over 32767, to 4 places. |
| `expectedIntent`, `expectedSlots`, `expectedTranscript` | The prompt's. |
| `description` | The speaker, condition, session and take, and the paired TTS case. |
| `speech` | The reviewed bounds, or else the detector's, as `[{"start": n, "end": n}]` in samples. |
| `sealed` | `true` when the speaker is sealed (see the split list). |
| `layer` | `recogniser`, on the split prompt only, as on its TTS case. |
| `speaker`, `session`, `condition` | Strings, from the session header. |
| `take` | The take number. |
| `reviewed` | `true` when the bounds came from `review.json`, else `false`. |

## The harness pin and the replay folder

Beside the manifest the assembler writes:

- `<out>/replay/`: a copy of every chosen take, under its own basename, and no other WAV. It is the harness's `--fixtures` folder, which the harness reads flat.
- `<out>/pin.json`: the store's harness manifest and pin. The assembler writes `gain`, `grammar`, `libvosk` and `modelConf` from the committed `NativeBridge~/harness/expectations.json` and one `{"file": "<basename>"}` per case. A baseline run of the harness (below) adds each case's `expectedFinals` and front-end pins from the desktop replay of the store's own takes. The assembler leaves an existing `pin.json` untouched when its regime keys and case list already match, so a re-run keeps the baseline; otherwise it rewrites it and says the baseline must be run again. Until the baseline has run, the harness replays nothing against it and the rig refuses it (`ReadPin` needs `_comment` and each case's `expectedFinals`, which only `--write-baseline` writes). This pin lives in the store, never in the repo, and is no re-pin of the committed `expectations.json`.

## The human's run order

Paths below are the human's store; run from the package repo's root in Git Bash, with the harness built per `Planning~/verification-recipe.md` binding 2b.

1. **Split, record, pull.** Before a speaker's first session, write their side into the split list with the split writer: `py Tests~/Fixtures/speakers.py D:/Workspace/VoXR-R5-store --seed <seed> --pilot S01 S02` for pilot speakers, who are written dev, and `py Tests~/Fixtures/speakers.py D:/Workspace/VoXR-R5-store --campaign S03 ...` for campaign speakers, who are split dev and sealed from the seed. It adds entries and never changes one. The recorder (`Planning~/features/r5-recorder-scene/recorder/README.md`) writes each session folder on the device at `r5-sessions/<session>/` under the app's persistent data path, `/sdcard/Android/data/<package id>/files/r5-sessions/`. Copy each new session folder from there into `<store>/sessions/`:
   ```bash
   MSYS_NO_PATHCONV=1 adb pull /sdcard/Android/data/<package id>/files/r5-sessions/<session> D:/Workspace/VoXR-R5-store/sessions/
   ```
   with `adb` the Android SDK's (`Planning~/verification-recipe.md`, "Android Toolchain Paths").
2. **Assemble.** `py Tests~/Fixtures/assemble.py D:/Workspace/VoXR-R5-store`. It checks the store, prints each `missing:` prompt and each `flag:`, and writes `corpus/`.
3. **Review flagged takes.** Listen to each flagged take, write its bounds into `review.json`, and assemble again until the flags are reviewed.
4. **Replay.** Write the store pin's baseline, then replay into a dump:
   ```bash
   (cd NativeBridge~ && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default \
     --fixtures D:/Workspace/VoXR-R5-store/corpus/replay --manifest D:/Workspace/VoXR-R5-store/corpus/pin.json --write-baseline)
   (cd NativeBridge~ && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default \
     --fixtures D:/Workspace/VoXR-R5-store/corpus/replay --manifest D:/Workspace/VoXR-R5-store/corpus/pin.json --dump D:/Workspace/VoXR-R5-store/corpus/dump.jsonl)
   ```
   then score it with the joined rig (sealed cases only with `--evaluate`):
   ```bash
   bash Planning~/features/coverage-in-selection/ab-rig/joined.sh --vary parser --dump D:/Workspace/VoXR-R5-store/corpus/dump.jsonl \
     --ref-a WORKTREE --ref-b WORKTREE --manifest D:/Workspace/VoXR-R5-store/corpus/manifest.json \
     --pin D:/Workspace/VoXR-R5-store/corpus/pin.json --out .scratch/r5-pilot
   ```
5. **Agreement.** `py Tests~/Fixtures/assemble.py --agreement D:/Workspace/VoXR-R5-store` prints, for each chosen take, the device's live finals beside the desktop replay's from the pin, names both libvosk builds, and counts agreements and disagreements. A take agrees when the two ordered lists of finals are equal. It is a report, never a gate, and exits 0 whatever the comparison finds; it exits 2 only on a store the assembler refuses or a missing pin.

## The test store

`py Tests~/Fixtures/assemble.py --make-test-store .scratch/r5/store` builds a synthetic store from the committed TTS fixtures for the proofs, and writes only under `.scratch/`. Each take is a TTS case with its lead padded to 0.5 s before the cue and a seeded noise floor near -60 dBFS added, so the detector has a real floor. S01 is a pilot speaker (sessions `S01-quiet-1` and `S01-quiet-2`, with a retake, an overflowed newest take and a prompt with no ok take); S02 is a sealed campaign speaker (`S02-quiet-1`, with one take crafted for each flag reason). `py Tests~/Fixtures/assemble.py --self-check` checks the assembler against it, and `bash Planning~/features/r5-assembler/prove.sh` runs every Run proof of the requirements.
