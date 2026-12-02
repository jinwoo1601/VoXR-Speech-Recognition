# bench-voices: BLOCKED, 2026-11-30

*Resolved 2026-12-02T14:10Z: the maintainer approved all 12 voices (A16); the trail's ruling row holds the words. The build went on to the landing.*

## Now, 2026-11-30T15:10Z: ready but for A16

Every criterion but A16 is proven on the tree at the trail's last row, against the real 12-voice Kokoro cache. The trail rows from 12:07Z on hold the commands and outputs, and landing.md summarises them. The independent review gave VERDICT ACCEPT and A6 PASS.

**A16, held: the maintainer listens to one clip per Kokoro voice and approves the 12 as usable English speech.** Play `C:\Users\excal\.cache\voxr-bench\voices\<id>\launch_one_missiles_target_hotel_one.wav` for each of af_heart, af_bella, af_nicole, af_sarah, bf_emma, bf_isabella, am_michael, am_fenrir, am_puck, bm_george, bm_fable and bm_lewis. The cache was re-rendered at 2026-12-01T13:52Z with the ruled per-voice speeds (af_bella, af_heart, af_sarah and am_fenrir at 0.8; am_puck at 0.85; the rest at 1.0). Clips from before then are gone. Give a verdict per voice. On approval of all 12, the build records it as a `ruling` row, opens the PR and reports FINISHED. A voice refused goes back to the human: drop it from the list (a requirements change) or re-render.

---

*Ruled 2026-11-30T12:06Z: the human chose option (a) in section 1 ("A"); built in 7795096 and ed43e4d. A16 remains held. The text below is the write-up as it stood at the stop.*

The build stops at ready on two things only the human can give. Phases 3–4 are built, the full check is green and the independent review's A6 finding is fixed. A crossed Kokoro run exposed a render defect, now fixed in `voices.py` (below). Every criterion that does not need the real Kokoro cache is proven below.

## 1. A ruling: a default `kokoro` install pulls GPL packages (A9; requirements §5)

§5 says: "Whether a default `kokoro` install pulls espeak-ng or phonemizer. If it does, A9 cannot be met by a default install: a stop for the human's ruling, never a removed check." It does.

- `bash Tests~/Fixtures/voices.sh` installed `kokoro==0.9.4` and fetched the model and 12 packs, then refused: `voices: GPL fallback installed: espeakng-loader, phonemizer-fork`, exit 2 (`.scratch/bv/render.out`). Nothing was written to `~/.cache/voxr-bench`.
- The cause: `misaki` 0.9.4's `en` extra requires `espeakng-loader` and `phonemizer-fork` (`phonemizer-fork`'s licence: GPL), and `kokoro`'s own requirement is `misaki[en]`. Removing them is not enough: `kokoro/pipeline.py:5` runs `from misaki import en, espeak`, and `misaki/espeak.py` imports both.
- A GPL-free install works, measured. A probe venv (`~/.cache/voxr-fixture-gen/kokoro/probe-venv`) had both packages uninstalled, and `misaki.espeak` was stubbed as an empty module before `kokoro` was imported (`.scratch/bv/probe/probe.py`, six lines). KPipeline then logs that the espeak fallback is off. It rendered all 12 voices × 31 clips, every clip passing the generator's truth scan, in 5 min 10 s (`.scratch/bv/probe/run.out`). That venv's `pip list` has no `espeak` or `phonemizer` name. The bench then ran on that audio: `bench.sh --voices all` exit 0, `372/372 clips' speech truth verified`, each of the 12 header lines carrying `kokoro 0.9.4` and a 12-hex model digest (`.scratch/bv/kvoiced/report.md`). For af_heart: 14/15 correct fires, corpus WER 0.0317, 0 false fires on 16 negatives.

**The options:**

| Option | What changes | A9 | Cost |
|---|---|---|---|
| **(a) Uninstall and stub (recommended)** | `voices.sh` uninstalls the two packages after its `pip install` and installs `en_core_web_sm` 3.8.0 (MIT), so the render is offline after the bootstrap. `voices.py` stubs `misaki.espeak` before it imports `kokoro`. | Met as written | Tied to `kokoro` 0.9.4's import layout, which is already pinned. One stub. |
| (b) Keep the GPL packages in the local venv | Reopen requirements: F9 and A9 drop the `pip list` clause. The OOV refusal still runs before synthesis, so espeak is never called. | Changed | The locked text changes. A GPL component sits in the toolchain. |
| (c) No Kokoro | The bench ships with its voice support but no Kokoro cache: the `voices: baseline only` path. | Unmet | The work's purpose is lost. |

On (a), the build makes the small `voices.sh`/`voices.py` change. It renders the real cache with `bash Tests~/Fixtures/voices.sh`, re-proves A1, A2, A5, A7, A9 and A10 on it, re-runs the full check, and opens the PR.

## 2. A16 is held: the maintainer's listening approval

A16 is on the Hold-list ("Put it on the hold"). It is owed on the real cache at `$CACHE/voices/<id>/`, which exists only after ruling 1. To listen early, the probe's clips are at `.scratch/bv/probe/k1/voices/<id>/*.wav` in this tree. They come from the same model and packs, but a re-render will not repeat their bytes (Determinism, below).

## Evidence so far (tree `8af833e` and later)

| # | State | Evidence |
|---|---|---|
| A1 | Not proven: the real cache is unrendered (ruling 1) | Probe equivalent: 12 dirs × 31 WAVs + `voice.json` under `.scratch/bv/probe/k1` |
| A2 | Self-check half proven; bench half shown on probe Kokoro audio | `voices.sh --self-check` 17/17; `372/372 clips' speech truth verified` (`.scratch/bv/kvoiced.out`) |
| A3 | Proven | fast and `grid --seed 7` reports from this tree and a `main` worktree (`.scratch/bv/main-wt`) `cmp` equal with `- Staged from:` dropped; no diff under `Tests~/Fixtures/audio` or `expectations.json` |
| A4, A8, A11, A12 | Proven on the stand-in cache, re-run by the builder | A4 exits 3 naming `approach_target_alpha_one.wav`, with no `voice/` and no report. A8 prints the baseline-only line, then names `bf_emma` missing and reports 11. A11 exits 2 naming adr-0003. A12 exits 2 for `af_nobody`, listing the 12, and for `af_sarah: cease_fire.wav: sha256 differs from voice.json`. |
| A5, A7 | Proven on probe Kokoro audio; to re-prove on the real cache | `.scratch/bv/kvoiced/report.md`. A two-voice run lists only those two (`.scratch/bv/two`). |
| A6 | Fixed after the review's FAIL | The reviewer found the pooled `dump end: … passed 0` line, the only failure. `8af833e` removes it. |
| A9 | Live toys pass; `pip list` fails on the default install | `--self-check --live` 19/19, `zorblax` refused in `a` and `b`; the default venv lists `espeakng-loader 0.2.4`, `phonemizer-fork 3.3.2` |
| A10 | Proven on the stand-in; on Kokoro audio after the render fix | Stand-in: `cross1`/`cross2` reports `cmp` equal, `cond/` WAVs equal the grid baseline's, 2024 s and 2090 s. Kokoro, ungated probe render: exit 2 on the speed-stage truth rule (below). Kokoro, gated render: exit 0 in 2496 s, a curve per voice per speed with its n, 580/580 `cond/` WAVs equal the grid baseline's (`.scratch/bv/kcross3`). |
| A13 | Proven in substance | `git diff main...HEAD -- NativeBridge~ Runtime Tests~/Fixtures/audio` empty; Command 3 exit 0. The harness prints `"passed": 52, "total": 52` as JSON, not the literal `passed 52 / total 52` A13 quotes. |
| A14 | Proven | DocCheck exit 0, `66/66 doc claims verified against the real parser.` |
| A15 | Proven | `UNITY_TIMEOUT = 360`; the full check's `PlayMode: 792/792/0/0 exit=0 wall=118s` |
| A16 | Held | Above |

**Determinism (§5, settled by trying).** Kokoro on CPU does not repeat its bytes. af_heart and bf_emma, each rendered twice, differ on 31/31 clips by up to 17743 in sample value, with equal lengths. A re-render makes a new render id. The cache is the audio, and its digests catch any change (architecture.md, *Determinism*).

**The render defect a crossed Kokoro run found (fixed, `voices.py` `gated`).** On the ungated probe render the crossed run stopped with exit 2 after 873 s: `clip "neg_oos_where_is_everybody__bf_isabella__s0.9-snr20.wav": truth rule failed on the speed stage: segments=1/1 end=93142 last=94185 diff=-1043`. The cause is Kokoro's tails, which decay just under the −40 dBFS floor long after the speech end. 31 probe clips hold |s| ≥ 290 more than 860 samples past their end, against 3 stand-in clips. The speed stage's interpolation lifts such a tail over the floor. The fix silences each clip after its last sample at the floor. Truth and the 960-sample tolerance are unchanged. A gated 12-voice render then crossed the grid with exit 0. The real cache must be rendered with it, so it is part of the re-render after ruling 1.
