# bench-voices: landing note

**Why.** Every bench number came from one synthetic speaker, so a speaker-dependent regression stayed invisible until a Quest session. The maintainer can now run the bench's 31 voiced cases (15 spoken positives, 16 negatives) in 12 Kokoro-82M voices beside the baseline Piper voice. Each voice is reported on its own, and the baseline still ties byte for byte to its pins.

**What changed.**
- `host_run.py`: `UNITY_TIMEOUT` 180 → 360 s (bpm-3, A15), with the recipe's text.
- `bench.sh --voices all|<ids>` runs the voiced harness pass, then `--bench run` with a voice block. With `--condition grid --seed n` each voiced clip also crosses the grid.
- `BenchVoices.cs` holds the voice block's typed input and one `Result` per voice, with positives and negatives apart. The header gains per-voice provenance lines and a TTS-only, provisional label. Each voice gets latency, accuracy, totals, negatives and, when crossed, speed curves.
- `BenchConditions.cs` extracts `cond/`'s writer so the crossing reuses it. `cond/` output is byte-equal to before.
- `voices.sh` and `voices.py` follow the human's ruling (a). They drop Kokoro's GPL espeak fallback, silence each clip after its speech, and re-synthesize a clip whose speed-stage truth is unstable. At the maintainer's listening ruling, five voices render slower as their baseline: af_bella, af_heart, af_sarah and am_fenrir at Kokoro speed 0.8, and am_puck at 0.85. Each record and header line names its speed.

**Scope.** Rig and render tooling only. `NativeBridge~/`, `Runtime/`, the committed fixtures and the pins are untouched. Nothing Kokoro is committed. The cache lives in `~/.cache/voxr-bench`.

**Trade-offs.** Kokoro does not repeat its bytes on CPU, so the cache is the audio and a re-render makes a new render id. The render carries a hand-kept copy of `BenchConditions.Resample`. It also mildly favours draws with stable endings. A crossed 12-voice run takes about 41 min against about 4 min for a grid run. No budget was ruled.

**What it could break.** A no-voice run cannot change (A3). A voiced run stops with exit 2 on a stale or altered cache, by design. A change to `Resample` or `Speeds` must also change `voices.py`'s `unstable`.

**How it was proven.** On the real 12-voice Kokoro cache:
- A1 and A2: 372 clips, 372/372 truth verified.
- A5 and A7: all 12 voices scored, and a two-voice run listing only those two. Each header line names `kokoro 0.9.4` and a model digest.
- A10: two crossed runs `cmp`-equal, 36 voice × speed curves, `cond/` 580/580 equal to a grid run's.
- A4, A8, A11 and A12: each stop named, with its exit code.
- A9: 21/21 self-checks with `--live`; no espeak or phonemizer in the venv.
- A3: fast and grid reports equal `main`'s.
- A13, A14 and A15: harness 52/52, DocCheck 66/66, and the full check green on the head.
- An independent review covered A6 and the diff.
- A16: the maintainer approved all 12 voices by listening, 2026-12-02.

**Look-list.**
- One voiced report, `.scratch/bv/voiced/report.md`.
- One crossed report, `.scratch/bv/cross1/report.md`.
- The tempo samples the maintainer compared, `.scratch/bv/tempo/`.

## Follow-ups
- A rushed-speech stress set, from the maintainer's words at A16: "keep 1.0 samples for comparison testing … to test how well can voxr recognize an accurate, but rushed order, to what degree." The five slowed voices would also run at speed 1.0, each variant reported as its own voice and never pooled with its baseline. This needs its own requirements, since it changes A1, A5 and A7's counts and naming.
- Crossed-run status line: in a crossed run, `voices: … clips written to voice/` counts only clean copies. The next line and the header give the full count.
- Stand-in voices: in stand-in runs, the voices label reads `TTS-only (Kokoro-82M)`. The per-voice line does say `stand-in, not a Kokoro voice`.
- Stale `voice/` folder: a hand-run `--bench run` naming a condition, over a stale `voice/` that has no `conditions.json`, stops with a raw FileNotFoundException where a named exit 2 belongs. This cannot happen through `bench.sh`.
- Speed check precision: `voices.py`'s `unstable` sums in numpy's order, so a sample exactly at the floor can be judged differently from the rig's sequential C# sum. The result is an extra re-synthesis, or a crossed run's named exit 2. The independent review found it harmless on today's cache.
- `--out` guard: `BenchVoices.OutCheck` accepts `.scratch` anywhere in the path, which is weaker than `bench.sh`'s `.scratch/` prefix rule. This is reachable only by calling `--bench voice` directly.
