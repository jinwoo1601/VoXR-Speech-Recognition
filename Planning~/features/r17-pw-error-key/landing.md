# Landing note - r17-pw-error-key

## Why

Item `r17-partial-words-follow-up-2`. `VoxrSpeechRecogniser.DispatchJsonResult` read any result JSON containing `"error"` as a bridge error. A final or partial whose word was "error" was dropped, and `OnError(RingBufferOverflow)` fired instead. This already happened for finals, and would have happened for every words-on partial once r17-runtime turns them on.

## What changed

- `Runtime/VoxrSpeechRecogniser.cs`. The error probe is now `json.StartsWith("{\"error\":")` in place of `IndexOf("\"error\"")`.
- `Runtime/VoxrJsonParser.cs`. `KeyError` becomes `ErrorPrefix`, the bridge's prefix. Nothing else read `KeyError`.
- `Tests~/Runtime/VoxrErrorPayloadTests.cs`. New tests that drive the real dispatcher with libvosk-shaped payloads. A final, a words-off partial and a words-on partial whose word is "error" each reach `OnResult` or `OnPartialResult` and raise no error. The bridge's two error payloads each still raise `OnError` with their own code and no result.
- `CHANGELOG.md`. One Unreleased entry under Fixed.

## Scope and trade-offs

Managed-only. This is option A from r17-pw-issues' explore notes. The native bridge is not touched, so no rebuild and no Quest check are needed. Option C (signalling errors out of band) was rejected as more than the defect needs. The check now depends on the bridge keeping its `{"error":` prefix. A new bridge error written in another shape would be read as a result. Both current payloads, at `vosk_bridge.cpp:190` and `:249`, have the prefix.

## What it could break

A bridge error payload that doesn't begin with `{"error":` would no longer raise `OnError`. The reviewer checked that none exists today, on either the device path or the Editor path. The Editor backend reports its errors through `fireError` and never as JSON.

## How it was proven

- Red first. On the unfixed code, PlayMode ran 809 tests with 3 failures. The failures were exactly the three "error"-word tests, each with a spurious `RingBufferOverflow`. The two bridge-error cases passed.
- Green. The full check passed on the fix commit with EditMode 242/242 and PlayMode 809/809. It was run again on the pull request's head, whose result is in the trail's report row.
- An independent opus reviewer, briefed from the item and the diff, returned APPROVE with no blocking findings. Its non-blocking note about a wrong comment was fixed: libvosk's empty-final shortcut `{"text": ""}` does not start with `{\n`. Its other note was left as is: `OnFinalResult` is named in the changelog but not asserted, and it fires from the same call as `OnResult`.

## Follow-ups

- None.
