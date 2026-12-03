# Landing note: bench-trial-fixes

**Why.** The Long Burn benched itself on VoXR main and filed three defects against the desktop audio bench. Issue #209: a wrong or false fire did not say what fired. Issue #210: the pause ladders were benched in the Piper voice only. Issue #211: one word Kokoro's G2P cannot pronounce stopped every voice render. A consumer benching their own corpus had a workaround for each. After this change they need none.

**What changed.** All of it is in the bench (`Planning~/features/coverage-in-selection/ab-rig/`), the voice renderer (`Tests~/Fixtures/voices.py`, `voices.sh`) and three CHANGELOG lines.
- **#209.** Each scored outcome keeps every fire's command, in order. `cases.json` writes them per case as `fired`, with intent and slots. The ab verb reads them back and refuses a case whose `fires` disagrees. The fast, conditioned and per-voice accuracy tables gain a `Fired` column. It reads `intent(name=value, ...)`, joined by `; `, on each row that is not correct, and `-` on the rest.
- **#211.** A manifest case may carry `respell`, an object of word to spoken text. Both engines speak the respelt text, and the G2P check runs on it. Scoring reads the phrase as written. The bench's strict manifest reader validates `respell`. A word with no phonemes still refuses the render (bench-voices A9), and the refusal now names the `respell` key.
- **#210.** `voices.sh --pauses` voices the 36 pause cases too, and marks the render with `"pauses": true`. `bench.sh --voices <ids> --voice-pauses` benches them clean. A cache rendered the other way is refused, naming the flag.

**Scope.** Nothing under `Runtime/`, `NativeBridge~/` or the committed fixtures changed. No fast or full check runs the bench.

**Trade-offs.**
- #210 sits behind a flag, not on by default. Default-on would refuse every existing voice cache until it was re-rendered, and would move every voiced number.
- `--voice-pauses` with `--condition` is refused. Crossing the pause cases with conditions is new work on the curves.
- `bench-ab.sh` does not pass `--voice-pauses` yet, so an A/B cannot voice the pause cases.
- #211 respells by whole space-separated word, case-sensitive. It does not skip the phrase, because the voiced set's record check must stay exact.

**What it could break.**
- `report.md`'s accuracy tables have one more column, so anything that parses them by position shifts. Nothing in the repo does.
- `cases.json` from before this change has no `fired`, so the ab verb refuses it. Re-run both arms.
- The voice record now also keeps `leadSilenceSeconds` and `noiseFloorDbfs`, and the record check compares them. A stale pause render would otherwise pass. The default voiced set holds neither key, so existing caches still pass, as a default-cache run showed (exit 0, 31 clips).

**How it was proven.**

| Check | Result |
|---|---|
| metrics-check | 80/80, new rows 77-80 for #209 |
| voice-check | 47/47, new rows 38-42 for #211 and 43-47 for #210 |
| condition-check | 38/38 |
| `voices.sh --self-check` | 26/26 |
| `voices.sh --self-check --live` | 30/30 |
| fast bench run | 52/52 cases with `fired` |
| A/B run | reads the new `cases.json` |
| af_heart and stand-in renders with `--pauses` | 67 clips each |
| `bench.sh --voice-pauses` run | exit 0. The 36 pause clips scored 26 correct-fire, 7 missed and 3 wrong-slots |
| cache rendered with pauses, run without the flag | refused, naming the flag |

The rows in `trail.md` hold the commands and their results. An independent review accepted the diff with nothing blocking. The full check is green on the pull request's head.

The reviewer's notes are not defects against the items:
- voices.py does not validate `respell` itself. A malformed `respell` crashes the render or is silently ignored, and the bench's reader refuses it only at bench time.
- A `--pauses` render has run on af_heart and the Piper stand-in only. The other ten Kokoro voices have not been rendered with the pause cases.
- The `Fired` cell is not escaped for a `|` inside a slot value.
- A corpus with no pause cases, rendered with `--pauses`, writes no mark. `--voice-pauses` is then refused.
- Several toys build an outcome with `FireTimes` but no `Fired`.

The delegate saw something nobody has probed yet. Two Kokoro re-renders of af_heart, on unchanged kokoro, misaki and model versions, differed in their audio. Their pause clips scored 23/10/3 and 26/7/3. Compare voiced figures from the same render only.

**Look-list.**
- `.scratch/btf/voiced-p/report.md` shows the af_heart section with the pause clips and the `Fired` column.

## Follow-ups

- None.
