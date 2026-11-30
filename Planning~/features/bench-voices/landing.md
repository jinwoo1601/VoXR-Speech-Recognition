# bench-voices: landing note (ready; waits on blocked.md)

**Why.** Every bench number came from one synthetic speaker, so a speaker-dependent regression was invisible until a Quest session. The maintainer can now run the bench's 31 voiced cases (15 spoken positives, 16 negatives) in 12 Kokoro-82M voices beside the baseline Piper voice. Each voice is reported on its own, and the baseline still ties byte for byte to its pins.

**What changed.**
- `host_run.py`: `UNITY_TIMEOUT` 180 → 360 s (bpm-3, A15), and the recipe's text with it.
- `bench.sh --voices all|<ids>`: the voiced harness pass, then `--bench run` with a voice block. With `--condition grid --seed n` each voiced clip also crosses the grid.
- `BenchVoices.cs`: the voice block's typed input (`Inputs`) and one `Result` per voice with clean and per-step parts. Positives and negatives are kept apart. The header gains per-voice provenance lines and the TTS-only, provisional label. Each voice gets latency, accuracy, totals, negatives and, when crossed, curve sections.
- `voices.py`: each voiced clip is silenced after its last sample at the −40 dBFS floor. Kokoro's sub-floor tails otherwise broke the speed stage's truth rule in a crossed run.
- `BenchConditions.cs`: `cond/`'s writer is extracted into four functions so the crossing reuses it. `cond/` output is byte-equal to before.

**Scope.** Rig and render tooling only. `NativeBridge~/`, `Runtime/`, the committed fixtures and the pins are untouched (A13). Nothing Kokoro is committed. The cache lives in `~/.cache/voxr-bench`.

**Trade-offs.** Kokoro does not repeat its bytes on CPU, so the cache is the audio and a re-render makes a new render id. A crossed 12-voice run takes about 34 min against about 4 min for a grid run. No budget was ruled. Voices never rank decoders (adr-0008).

**What it could break.** A no-voice run cannot change: fast and grid reports `cmp` equal to `main`'s with the stamp masked (A3). A voiced run can stop with exit 2 on a stale or altered cache, by design.

**How it was proven.**
- Full check green: EditMode 239/239, PlayMode 792/792 in 118 s, meta check PASS.
- DocCheck 66/66 and voice-check 37/37.
- A4, A8, A11 and A12 on a stand-in cache; A5 and A7 on probe Kokoro audio; A10's reports `cmp` equal on the stand-in, and a gated Kokoro crossed run exits 0.
- An independent review: its A6 finding is fixed in `8af833e`, and its other finding is blocked.md §1.

**Look-list.**
- One voiced `report.md` (`.scratch/bv/kvoiced/report.md`).
- The probe clips under `.scratch/bv/probe/k1/voices/`.

## Follow-ups
- Crossed-run status line: in a crossed run, `voices: … clips written to voice/` counts only clean copies. The next line and the header give the full count.
- Stand-in voices: in stand-in runs, the voices label reads `TTS-only (Kokoro-82M)`. The per-voice line does say `stand-in, not a Kokoro voice`.
- Stale `voice/` folder: a hand-run `--bench run` naming a condition, over a stale `voice/` that has no `conditions.json`, stops with a raw FileNotFoundException where a named exit 2 belongs. This cannot happen through `bench.sh`.
