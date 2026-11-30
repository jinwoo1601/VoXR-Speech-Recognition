---
type: requirements
work: bench-voices
status: draft
locked: <set at G1: the date and the human's word, quoted>
sources:
  - Planning~/design-docs/audio-bench.md (locked at G1 2026-11-08, PR #197; §6 row `bench-voices`)
  - Planning~/design-docs/audio-bench/decisions/adr-0005-kokoro-voices.md
  - "the human's G0 words, 2026-11-30: \"Feat bench voices re enter it under 2.0.\""
  - the 1.x requirements and their rulings of 2026-11-22, at feat-bench-voices 852c2eb (merged here as 300b856)
---

# bench-voices requirements

## 1. Why

This work is for the maintainer measuring a Phase D change on the desktop bench. Every bench number today comes from one synthetic speaker, Piper `en_US-lessac-medium`. R6-evaluation-methodology.md :259 says: "Any speaker-dependent regression is invisible by construction". This work runs the bench's cases in 12 Kokoro-82M voices beside that baseline voice. A change that breaks on other speakers then shows before a Quest session (adr-0005), while the baseline's pinned transcripts never move. More voices are still TTS: they show where a change breaks, and never rank decoders or prove a gain (C12; adr-0005 Consequences; adr-0008).

The thing protected when a tradeoff forces a cut: the baseline voice still ties exactly to the pins, and voice results are never pooled into one pass rate.

The work is re-entered under the 2.0 harness on the human's word, "Feat bench voices re enter it under 2.0." (2026-11-30). The 1.x rulings of 2026-11-22 stand.

## 2. Scope

- In:
  1. Kokoro-82M (Apache-2.0) as a second voice source: each case is a clip × condition × voice. It is rendered once into an untracked local cache outside the repository. Nothing Kokoro is committed (1.x ruling R1, "Local cache (Recommended)").
  2. The voiced set: the 15 spoken non-pause phrases and the 16 negative phrases (R2, "Phrases + negatives (Recommended)"), in 12 voices: af_heart, af_bella, af_nicole, af_sarah, bf_emma, bf_isabella, am_michael, am_fenrir, am_puck, bm_george, bm_fable, bm_lewis (R4, "Top-graded 6F/6M (Recommended)"). The count is provisional → the tuning pass.
  3. Voices run clean by default and cross the condition grid on request (R3, "Cross on request (Recommended)").
  4. Per-voice reports naming each voice's id, licence, Kokoro version and model digest, labelled TTS-only and provisional; the baseline-only fallback when Kokoro is absent.
  5. Item bpm-3: `Planning~/host-run/host_run.py`'s `UNITY_TIMEOUT` raised from 180 s to 360 s, as the build's first commit, before any gate. It is in scope because this work's Done needs the full check green on the landing tree, and PlayMode ran 175–181 s against 180 s at this branch's 1.x gate. The human's 1.x ruling was "Fix BPM-3 first". (Open question Q1 for the lock.)
  6. Already built under 1.x and taken in by merge 300b856: Phase 1 (8a36671: `Tests~/Fixtures/voices.py`, `voices.sh`, `generate.py`'s `build_case(case, speak)`) and Phase 2 (852c2eb: `BenchVoices.cs` and the ab-rig wiring in `Planning~/features/coverage-in-selection/ab-rig/`). Phases 3–5 of `architecture.md`'s build plan remain: the scored voiced run and report, voices across the grid, Kokoro and the closing gate.
- Out:
  1. Re-pinning or editing the committed Piper fixtures, the negative renders or `NativeBridge~/harness/expectations.json`. A re-pin is on the hold-list; none is planned.
  2. Ranking decoders or decoder configurations on TTS-only audio; being a verification gate (adr-0008). These are the design's non-goals.
  3. Paced voices (refused, adr-0003). Paired A/B runs and significance tests — `bench-ab-report`. Tuning the voice count or list — the tuning pass. Voicing the 36 pause cases or the silence case (R2).
  4. Any change to `NativeBridge~/`, `Runtime/`, or the bridge's public interface. One found needed is a scope stop.
- Depends on: none outstanding. `bench-fast-replay` (PR #198), `bench-paced-mode` (PR #199) and `bench-conditions` (PR #201) are merged. Kokoro provisioning is needed before A1, A2's Kokoro half, A9 and A16 can be proven (Q2).

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `BENCH` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`; `CACHE` for `${XDG_CACHE_HOME:-$HOME/.cache}/voxr-bench`. Each criterion is proven at G2 on the tree that lands, whatever an earlier phase showed.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | The 12 voices rendered: after the render the cache holds, per named voice, a `voice.json` record and the 31 voiced clips, 372 clips in all; nothing new is tracked in the repository. | Run: `bash Tests~/Fixtures/voices.sh`, then `find "$CACHE/voices" -name '*.wav' \| wc -l` prints 372, `ls "$CACHE/voices"` lists exactly the 12 ids, and `git status --short` shows no path outside `.scratch/`. | no | F1; R1, R2, R4 |
| A2 | Every voiced clip has the generator's layout (48 kHz mono 16-bit, 0.3 s lead, 1.0 s tail, peak in [0.04, 0.4]) and its speech truth by the same −40 dBFS scan as the committed fixtures. | Run: `bash Tests~/Fixtures/voices.sh --self-check` passes with its known-value truth toy exact; `BENCH --voices all --out .scratch/bv/voiced` passes the voice verb's format, peak, digest and truth checks on all 372 clips (a failing clip stops it with exit 2, named). | no | F2; adr-0006 |
| A3 | With no voice named the bench is unchanged: fast and grid reports equal `main`'s, and the committed fixtures and pins are untouched. | Run: `BENCH --out .scratch/bv/base-fast` and `BENCH --condition grid --seed 7 --out .scratch/bv/base-grid` in this tree and in a `git worktree` of `main`; each pair of `report.md` files `cmp` equal once the line beginning `Staged from:` is dropped from both (the human's 2026-11-22 ruling, "Mask the stamp (Recommended)"); `git diff --stat main...HEAD -- Tests~/Fixtures/audio NativeBridge~/harness/expectations.json` prints nothing. | no | F3 |
| A4 | The clean reference first: a voiced run checks all 52 baseline cases against the pins before anything voiced, and on a mismatch gives no numbers, names the case and exits non-zero. | Run: copy `NativeBridge~/harness/expectations.json` to `.scratch/bv/pin-mut.json`, alter one case's expected finals, run `BENCH --pin .scratch/bv/pin-mut.json --voices all --out .scratch/bv/mut`; it exits 3, names that case, and writes no `voice/` directory and no report. | no | F4; adr-0003 |
| A5 | A voiced run scores each voiced clip once per named voice — command class, WER, ECE/NCE, signed audio-time latency offsets — and a named subset runs only that subset. | Run: `BENCH --voices all --out .scratch/bv/voiced` exits 0 and its report holds each of the 31 voiced clips once per each of the 12 voices with those scores; `BENCH --voices af_heart,bm_lewis --out .scratch/bv/two` lists only those two voices. | no | F5; R3 |
| A6 | Results are per voice and never pooled: no figure spans voices, every curve or rate point states its n in phrases, and each voice's negative-set false fires stand apart from its positive set, never netted. | Agent: an agent that did not write the code reads A5's 12-voice report and A10's crossed report against this criterion and F6 of the 1.x requirements, and names any pooled figure or point without its n. | no | F6; design :132; R6 :198, :370; adr-0007 |
| A7 | Every voiced report's header names the full config and, per voice, its id, licence, engine, Kokoro package version, model digest and render id, and is labelled TTS-only and provisional. | Run: in A5's `report.md` header, each of the 12 ids appears on a line with its licence, `kokoro 0.9.4` and a 12-hex model digest, and `grep -c 'TTS-only'` and `grep -c 'provisional'` each print at least 1. | no | F7, F10; adr-0005, adr-0008 |
| A8 | Not provisioned is not an error: with no cache the run gives the baseline voice only and says so; with some voices missing it names them and runs the rest. | Run: `BENCH --voices all --audio-root .scratch/bv/empty --out .scratch/bv/np` prints `voices: baseline only — Kokoro not provisioned` and exits 0; with a copy of the cache under `.scratch/bv/partial` lacking one voice's directory, `BENCH --voices all --audio-root .scratch/bv/partial --out .scratch/bv/part` names that voice missing and reports the other 11. | no | F8; adr-0005 |
| A9 | The render refuses, naming the phrase and the word, any phrase with a word Kokoro's English lexicon cannot pronounce, and no GPL component is needed to render. | Run: `bash Tests~/Fixtures/voices.sh --self-check --live` passes, its invented-word toy refused by name; the Kokoro venv's `pip list` holds no name containing `espeak` or `phonemizer`. | no | F9; R6 :18, :321 |
| A10 | On request voices cross the condition grid, a curve per voice per condition with its n; the same seed gives the same report; voices never move the conditioned baseline audio. | Run: `BENCH --voices all --condition grid --seed 7 --out .scratch/bv/cross1` and again into `cross2` both exit 0 and their `report.md` files `cmp` equal; each voice × condition has a curve stating its n; the `cond/` WAVs of `cross1` `cmp` equal those of `.scratch/bv/base-grid`; the wall time is recorded (no budget). | no | F11; adr-0004; R3 |
| A11 | Paced mode stays baseline-voice only: a paced run naming voices is refused with the reason. | Run: `BENCH --paced --voices all --out .scratch/bv/paced` exits 2 and names adr-0003. | no | F12; adr-0003 |
| A12 | Bad input is refused, never dropped: an unknown voice id is refused with the valid list; a cached clip with the wrong rate or a digest that differs from its record is named and stops the run. | Run: `BENCH --voices af_nobody --out .scratch/bv/bad` exits 2 printing the 12 valid ids; with one clip in a `.scratch/` copy of the cache overwritten, `BENCH --voices all --audio-root <that copy> --out .scratch/bv/bad2` exits 2 naming the voice and clip. | no | 1.x §6 |
| A13 | The bridge, its pins and the committed fixtures are untouched, and the desktop harness still passes 52/52. | Run: `git diff --stat main...HEAD -- NativeBridge~ Runtime Tests~/Fixtures/audio` prints nothing; `(cd NativeBridge~ && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default --fixtures "../Tests~/Fixtures/audio/tts" --manifest harness/expectations.json)` prints `passed 52 / total 52`. | no | F13; design §4 |
| A14 | The parser rig's published numbers still hold after the rig edits. | Run: the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. | no | Planning~/verification-recipe.md, DocCheck |
| A15 | bpm-3: the host run's Unity timeout leaves PlayMode a margin of about two runs. | Run: `grep -n '^UNITY_TIMEOUT' "Planning~/host-run/host_run.py"` prints `UNITY_TIMEOUT = 360`; the full check's `PlayMode:` line reads `exit=0 wall=<n>s` with n below 360. | no | memory~/items/bpm-3.md; the human's 1.x ruling "Fix BPM-3 first" |
| A16 | The maintainer listens to one clip per Kokoro voice and approves the 12 as usable English speech. | Human: the maintainer plays one cached clip per voice from `$CACHE/voices/<id>/` on the desktop and gives a verdict per voice; reported deferred until given, never claimed. | held — proposed, only if the human moves it onto the hold at the lock (Q3) | 1.x §9 |

Built under 1.x, to be re-proven here: Phase 1 showed A1's set, layout and record, A2's render half and A9's token rule on 12 Piper stand-in voices under `.scratch/`, with Commands 1–2 green; Phase 2 showed A2's bench checks, A4, A8, A11 at `bench.sh` and A12, with A3's masked `cmp` equal. Kokoro itself, A5–A7, A10, A13, A15 and A16 are unproven. The full check (`py "Planning~/host-run/full_check.py" --base main` with `meta_check.py`) runs EditMode and PlayMode, since `Tests~/` changes, and skips the native and samples gates, since no `NativeBridge~/`, `Runtime/` or `Samples~/` path changes; it builds no rig, so the rig's criteria are proven by the runs above.

Done also holds kernel rule 4's Done term.

## 5. Open questions

For the human at the lock:

- Q1 — bpm-3 in this work (recommended, taken): A15 raises `UNITY_TIMEOUT` here, as the build's first commit. It keeps the ruling's order, "Fix BPM-3 first", but not its form, a separate light-lane item merged before this branch re-gates. Keep it here, or move it out and make this work depend on it.
- Q2 — Kokoro provisioning (recommended: inside the grant): installing `kokoro` 0.9.4 with torch, fetching the Kokoro-82M v1.0 model and 12 voice packs (about 330 MB) and rendering the cache all write outside the work's tree (`~/.cache/voxr-fixture-gen/kokoro/`, `~/.cache/voxr-bench/`), past rule 4's grant. Either the lock extends the grant to running `bash Tests~/Fixtures/voices.sh`, or the maintainer runs it before the build. Without it A1, A2's Kokoro half, A9 and A16 cannot be proven and the build reports BLOCKED.
- Q3 — the listening approval (A16): the hold-list covers only on-device Quest criteria and an `expectations.json` re-pin. Move A16 onto the hold, so the landing waits for the maintainer's verdict, or drop it.

For the builder, settled by trying:

- Whether Kokoro renders the same bytes on every CPU run (the determinism probe). It decides only what a re-render may claim, recorded in `architecture.md`.
- Whether a default `kokoro` install pulls espeak-ng or phonemizer. If it does, A9 cannot be met by a default install: a stop for the human's ruling, never a removed check.
- The crossed run's wall time (A10), measured. No budget is ruled.
