# Landing note - bench-tidy

**Why.** Fifteen small backlog items left by the bench builds (bench-conditions, bench-paced-metrics, bench-fixture-regen, bench-voices, full-check-script). Each was a gap in the bench tooling: a type one swap from a silent bug, memory held too long, report lines that did not say what they measured, paths never run, and checks looser than their rule.

**What changed.**
- Rig (`Planning~/features/coverage-in-selection/ab-rig/`). `Clip` is a class with `Measured` or `Twin` records (BCN-2). Resample caches are per case (BCN-3). Paced lines name their condition (BCN-4). The RT60 text is ASCII (BCN-5). Metrics toys 81-87 cover CheckMatched, Paired, the paced render, Assemble and the applied-grammar guard (BPM-1). Owns visibility is fixed (BPM-2). The voices status counts conditioned clips (FU-2), the engine label comes from voice.json (FU-3), and a stale voice/ stops with a named exit 2 (FU-4). One `--out` rule, bench.sh's `.scratch/?*` from the tree root, serves the condition and voice verbs (FU-6). An applied grammar that is not JSON now stops 2 instead of throwing raw. This was found while driving BFR-2.
- `Tests~/Fixtures/voices.py`. The speed stage sums in the rig's order, bitwise equal to `BenchConditions.Resample` (FU-5).
- `Planning~/host-run/full_check.py`. The native desktop gate also fires on `Tests~/Fixtures/audio/tts/`. The samples gate is red unless the compile set holds every `Samples~` .cs on disk. The recipe has a dated note for both.
- BFR-1 and BFR-2 needed no code. Their untested paths were run and recorded in the trail.

**Scope.** Bench tooling, fixture scripts and the full-check script. No Runtime, Samples~, NativeBridge~ or fixture audio changed. The pin is untouched.

**Trade-offs.** Condition() now builds clips case by case, not step by step. The output is byte-identical because each clip's RNG is keyed per clip. When several clips fail at once, a different one may be the first to stop. Peak memory on the grid fell from 680 MB to 498 MB, one run each. The rest is the written clips' PCM, held until the write, which this item does not cover. bench-conditions plan-4 V7's one-time grep for the en-dash text would no longer match. That gate step is closed and is not rerun.

**What it could break.** The ASCII RT60 text also reaches `conditions.json`'s `room` field and the report's Room line, where BenchCurves still prints other ranges with an en dash. So a conditions.json built under an SLR28 root differs from one built at base. A hand-run of `--bench condition` or `--bench voices` with `--out` outside `<tree>/.scratch/` now stops where it once ran. bench.sh always passes a path under it. The samples gate adds one `dotnet msbuild -getItem` call after a green build.

**How it was proven.**
- Rig toys went from 80/47/38 to 87/53/39 (metrics, voice, condition). Each new toy turned red under a mutation that reverted its fix.
- A paced s1.0-snr10 bench.sh run gave cond/ byte-identical to the baseline at cfd6ee7 (66 files). Only the two BCN-4 lines and run timings differ. The grid cond/ is byte-identical too (583 files).
- voices.py self-check passed 27/27. 36 clips over 12 voices (11,672,728 samples) differ from the rig in 0 samples. Before the fix it was 3,190,090 of 9,010,908.
- The four bench.sh stops each exited 2 with their own message on fault refs.
- DocCheck passed 66/66. Full check green: EditMode 242/242, PlayMode 797/797. meta_check PASS.
- Independent review (a fresh agent, briefed from the items and the diff): ACCEPT, no blocking findings. Its non-blocking notes are in the trail. Two of them are concrete faults, filed below. The others are a shadowed name (`Speeds`, the local function over the field), the case-major stop order, no toy pinning the ASCII text, and voices.py's toy comparing against a Python copy of the rig, not .NET itself.

Skipped in Claude Code: the cursor-team-kit `deslop` and `no-comments` passes (the skills are not installed here).

## Follow-ups

- Rig toys voice 49-50 and condition 57 call `Path.Combine(BenchConditions.TreeRoot(), ...)`. Run from a stage outside any git tree, TreeRoot is null, and the check verb dies with ArgumentNullException instead of printing FAIL rows.
- `Joined.ParseGrammar` throws a raw ArgumentNullException on a null grammar, where a non-JSON one now stops 2 with the guard's message.
