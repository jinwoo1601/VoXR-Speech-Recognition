---
type: requirements
work: r17-partial-words
status: locked
locked: "2026-12-04, the human: \"Lock it\""
sources:
  - "Planning~/design-docs/r17-eager-commit/design.md (locked 2026-12-04, \"Lock it\"), backlog row r17-partial-words, The phases (Phase 2), Boundaries, Dynamics and failure modes (decoder cost), Status and open items"
  - "Planning~/design-docs/r17-eager-commit/decisions/adr-0009-kill-every-group-gated.md (the human's ruling 2026-12-04, \"Every group, gated (Recommended)\")"
  - "Planning~/design-docs/r17-eager-commit/recon/2026-12-04-vosk-partial-words.md (vosk 0.3.45 partial words: shape, per-word MBR conf, time base, extra compute)"
  - "Planning~/features/r17-rescore/findings.md and requirements.md (phase 1, the ungated truth re-score this reruns gated)"
  - "Planning~/features/r17-partial-words/trail.md (G0 2026-12-04T07:10Z, \"Merged\"; requirements rulings 2026-12-04T07:16Z, \"Internal only (Recommended)\" and \"Everything lands (Recommended)\")"
---

# r17-partial-words requirements

## 1. Why

This is for the maintainer (the human), who gives R17's verdict, kill or keep, and picks the stability setting T after this work. It is also for any future R37 reopening, which must cite the measured rate (ruling 8), and for r17-runtime, which opens only on a keep verdict.

R17 fires a command from a partial (eager commit on partials). Its kill, per the human's G0 ruling ("Agreed") and adr-0009, is the wrong-fire rate against the truth, read on the gated rerun, with every group deciding: kill if any group's gated wrong-fire rate is above ~1 %.

Phase 1 (r17-rescore) re-scored ungated. The bridge's partials carry text only (`vosk_bridge.cpp` :143-145), so eager condition 7, the confidence gate, never ran. Its one wrong fire was condition s0.9-snr5, "disengage" → cease_fire(), 1/10 at k=1, T=100 ms and T=200 ms.

vosk 0.3.45's `vosk_recognizer_set_partial_words` puts per-word start, end and an MBR conf on every partial (recon §1-2). The symbol is in both shipped libvosk binaries.

This work is the design's phase 2. It turns on partial words in both delivery paths, the native bridge and the Editor mic backend, behind an internal switch off by default. It carries the words and confidences to the partial probe. It reruns the probe gated on the four runs per group, with the per-partial decoder cost. Then the human gives the verdict.

What is protected when a trade-off forces a cut: with the switch off, nothing a consumer sees changes, and no decoder cost is added. The public partial-text event never changes. No figure is quoted without its n.

## 2. Scope

- In:
  1. A switch in the native bridge that calls `vosk_recognizer_set_partial_words` on the recognizer. It is off by default, and off after init, reset and grammar change unless set. With it off, the bridge's output is byte-for-byte as today.
  2. The same switch on the Editor mic backend (`Runtime/EditorMicBackend.cs`, which calls libvosk directly), off by default.
  3. The switch is internal only (the human's ruling, "Internal only (Recommended)"). It adds no public or protected member, no serialized or inspector field, and no doc of public API. The bench and the tests turn it on; consumers cannot.
  4. With the switch on, partials are still delivered only when their text changes, in both paths. Today both dedupe on the whole JSON (`vosk_bridge.cpp` :144, `EditorMicBackend.PartialMatchesLast`). Per-word times and confs would change that JSON on every decode. So the sequence of delivered partial texts, and every final, is the same with the switch on as off. `OnPartialResult` gets the same text.
  5. The desktop harness (`NativeBridge~/harness`) gains an option that turns the switch on for its run. Its dump then carries each partial payload with its `partial_result` words.
  6. The bench (`Planning~/features/coverage-in-selection/ab-rig/bench.sh`) gains `--partial-words`, which runs every harness pass with the switch on. With `--partial-probe`, the probe then hands TryEagerCommit the judged text's word confidences: the buffer's finals' token-aligned confidences, then each partial word's own conf. So eager condition 7 runs, at the minConfidence the staged recogniser carries, and the report states that value. Without `--partial-words`, the probe is ungated exactly as r17-rescore left it.
  7. The gated partial-probe report, per group and per probe setting (k=1, k=2, k=3, T=100 ms, T=200 ms; the probe's five, unchanged), never pooled. It gives the same truth-scored figures r17-rescore defined, now gated:
     - the wrong-fire rate as a fraction with both counts and the distinct-phrase count;
     - negative-clip would-be fires, apart;
     - rescues, with n;
     - the wrong fires the final path got right, as a count;
     - p50/p90 gain, with n.

     Beside each sits the same group's ungated row, from the same partials with a null confidence array, so the reader sees what the gate removed. It also lists each wrong fire and rescue clip, as r17-rescore's report does.
  8. The per-partial decoder cost on the host (the Windows MSVC build of the bridge): the time the partial-result call takes, with the switch on and with it off over the same clips, p50, p90 and max with n. It is labelled host-only, not a Quest figure.
  9. Partial vs final word times, reported, not judged (design Status, time base; recon §3 UNVERIFIED). Within a segment, for each partial word whose final word at the same index has the same text: the start-time difference, p50, p90 and max with n, per run.
  10. A findings page, Planning~/features/r17-partial-words/findings.md. Per group and per setting, it gives the gated wrong-fire rates beside the ungated, with rescues, gains, the decoder cost and the time-base figures. Each figure is copied from a named run's report with the command that made it. It gives each rate's resolution, as r17-rescore's page does. It names factually which groups read above ~1 % gated, per adr-0009's rule, but rules nothing. It neither declares R17 dead nor alive, nor picks T, nor claims a gain proven. It is labelled TTS-only and provisional (adr-0008).
  11. The rebuilt arm64 `libvosk-bridge.so` is committed to `Runtime/Plugins/Android/arm64-v8a/` (the recipe's step 2c, on a bridge ABI change).
- Out:
  1. The verdict (kill or keep) and the choice of T. Owner: the human, after this work's findings. It is recorded in the trail and decides whether r17-runtime opens. On any verdict, everything this work builds lands (the human's ruling, "Everything lands (Recommended)"). The landing waits for the held Quest check, not for the verdict.
  2. A public opt-in, and reading the per-partial decoder cost on a Quest. Owner: r17-runtime, where the opt-in exists (the human's ruling, "Internal only (Recommended)"). The design's Status line puts the Quest cost read at the human check. This ruling moves it to r17-runtime.
  3. The runtime path: the stability hold, the watermark, the early fire, and the double-fire tests. Owner: r17-runtime, only on a keep verdict.
  4. Any change to the parser (TryEagerCommit and its seven conditions) or to `Runtime/Commands/`. Owner: none, because the design takes the verdict unchanged.
  5. A re-pin of `NativeBridge~/harness/expectations.json`. Partial words touch only `PartialResult` (recon §5), so finals must not move. A needed re-pin is a scope stop for the human's ruling (hold-list).
  6. Stability settings beyond the probe's five; N-best and parse agreement (R12); default-on (waits for R5); R37 and retraction (closed, ruling 8). Owner: none this cycle.
  7. Human (R5) audio. The numbers stay provisional until it exists.
- Depends on: r17-rescore (merged, PR #217).

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `BENCH` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench.sh"`. `CHECK <verb>` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/r17-partial-words/stage recogniser && (cd .scratch/r17-partial-words/stage && dotnet build -v q --nologo && dotnet run --no-build -- --bench <verb>)`. `OUT` stands for `.scratch/r17-partial-words`. Each criterion is proven at G2 on the tree that lands. None is held except A17, the Quest check of the native-bridge change, which the hold-list (on-device Quest criteria) covers. The hold-list's other entries, a re-pin of NativeBridge~/harness/expectations.json and a person's listening approval of new TTS voices, cover none of them.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Off by default, nothing moves. With the switch off, the bench's output is as on main. | Run: `BENCH --buffer eager --window 2 --partial-probe --out OUT/base` here and in a `git worktree` of `main`. The two `report.md` files and the two `partial-probe.md` files each `cmp` equal once the line beginning `Staged from:` is dropped from both. `grep -c partial_result OUT/base/dump.jsonl` prints 0. | no | §2 In 1, 6; design Boundaries (no cost when off) |
| A2 | Partial words arrive. With the switch on, every non-empty partial in the dump carries `partial_result`, each word with `word`, `start`, `end` and `conf`, and its words joined by spaces equal its `partial` text. | Run: `BENCH --buffer eager --window 2 --partial-probe --partial-words --out OUT/clean` exits 0. `python3 "Planning~/features/r17-partial-words/partial_words_check.py" OUT/base OUT/clean` exits 0 and prints the count of partials checked and `0 failures`. | no | §2 In 1, 5; recon §1, §6 |
| A3 | The text event is unchanged. Per clip, the sequence of delivered partial texts and every final's text in OUT/clean's dump equal those in OUT/base's. | Run: the A2 command's output. The same script prints the clips compared and `0 differences`. | no | §2 In 4; design Boundaries |
| A4 | Finals are unchanged and nothing is re-pinned. The harness, with the switch on, matches the committed baseline. | Run: the recipe's step 2b harness command with the switch's harness option added exits 0 (52/52), and `git diff --stat main...HEAD -- "NativeBridge~/harness/expectations.json"` prints nothing. | no | §2 Out 5; recon §5 |
| A5 | The Editor mic path. On a replayed fixture through `EditorMicBackend`, with the switch off the partials carry no `partial_result`. With it on, they carry it, and the delivered partial texts and the recogniser's `OnPartialResult` texts are the same as off. The default is off. | Run: `py "Planning~/host-run/host_run.py" EditMode PlayMode` exits 0, and its results list the new tests for each of these cases, passing. | no | §2 In 2, 4 |
| A6 | Known toys for the gate. `partial-check` gains rows: a committing judged text with every confidence at or above minConfidence → Commit; the same with one word below → no Commit; buffer final confidences then partial word confidences, aligned token-for-token to the judged text; words with no confidence handled as the builder states; and the report's ungated row for the same partial unchanged from r17-rescore's rule. | Run: `CHECK partial-check` exits 0 with every row passing, the existing rows included, each case above a named row. | no | §2 In 6-7 |
| A7 | Clean, gated. | Run: the A2 bench command's `OUT/clean/partial-probe.md` gives, per setting, the gated truth row (wrong-fire rate with n and phrase count, negative would-be fires apart, rescues, wrong fires the final got right, p50/p90 gain with n) beside the ungated row. | no | §2 In 7 |
| A8 | Grid and negative set, per condition, never pooled. | Run: `BENCH --buffer eager --window 2 --condition grid --seed 7 --partial-probe --partial-words --out OUT/grid` exits 0. Its `partial-probe.md` gives each setting's gated and ungated rows per each of the 12 conditions with n, and negative would-be fires per condition apart. | no | §2 In 7; adr-0009 |
| A9 | Voices, per voice. | Run: `BENCH --buffer eager --window 2 --voices all --partial-probe --partial-words --out OUT/voices` exits 0. Its `partial-probe.md` gives each setting's gated and ungated rows per voice with n. Where Kokoro is not provisioned, it says `voices: baseline only — Kokoro not provisioned` and the findings page says so. | no | §2 In 7 |
| A10 | Paced. | Run: `BENCH --buffer eager --window 2 --paced --partial-probe --partial-words --out OUT/paced` exits 0, and its `partial-probe.md` gives the same gated and ungated rows. | no | §2 In 7 |
| A11 | The ungated rows reproduce phase 1. Since the delivered partial texts are unchanged (A3), every ungated truth cell in A7-A10's reports equals r17-rescore's for that group and setting. | Run: `python3 "Planning~/features/r17-partial-words/reproduce.py" OUT` exits 0, prints `0 mismatches` and the number of cells compared, which equals every truth cell in Planning~/features/r17-rescore/findings.md's per-run tables. | no | §2 In 7; r17-rescore findings |
| A12 | Decoder cost, host-only. | Run: each of A7-A10's `partial-probe.md` has a decoder-cost section: the partial-result call's time with the switch on and off over the same clips, p50, p90 and max with n. `grep -ci 'host-only'` on each prints at least 1. | no | §2 In 8; design Dynamics (decoder cost); recon §4 |
| A13 | Time base, reported. | Run: the A2 script prints, per run directory given, the partial-vs-final start-time difference p50, p90 and max with n, and the findings page carries those figures. | no | §2 In 9; design Status (time base) |
| A14 | Honest header. Each of A7-A10's `partial-probe.md` states TTS-only, provisional, that the confidence gate ran (with the minConfidence value), and adr-0009's kill rule. | Run: `grep -c 'TTS-only'`, `grep -c 'provisional'`, `grep -ci 'confidence gate'` and `grep -c 'adr-0009'` on each print at least 1, and `grep -ci 'gate bypassed'` prints 0 for the gated runs. | no | §2 In 7; adr-0008; adr-0009 |
| A15 | No public surface, no parser change. | Run: `git diff main...HEAD -- Runtime \| grep -E '^\+.*(public \|protected \|\[SerializeField\])'` prints nothing; `git diff --stat main...HEAD -- Runtime/Commands Documentation~/api` prints nothing. | no | §2 In 3; §2 Out 4; the human's ruling "Internal only (Recommended)" |
| A16 | The shipped bridge carries the switch, and the bridge still builds. | Run: the recipe's *Building NativeBridge* block exits 0, and `grep -c -a "<the switch's export, as NativeBridge~/src/vosk_bridge.h declares it>" Runtime/Plugins/Android/arm64-v8a/libvosk-bridge.so` prints at least 1. | no | §2 In 11; verification recipe 2a, 2c |
| A17 | On the Quest, with the host D:\Workspace\VoXR TestGround built to device from this tree, the switch at its default (off): mic capture recognises commands, OnApplicationPause on doff or the system menu behaves as on main, and the bridge raises no new error in logcat. | Human: the project's Human check, reported deferred, never claimed. | yes | hold-list (on-device Quest criteria; any native-bridge change); design Boundaries |
| A18 | The rig's existing checks still hold. | Run: `CHECK metrics-check`, `CHECK condition-check` and `CHECK voice-check` each exit 0 with every row passing; and the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. | no | regression |
| A19 | The findings page tells the truth. Every figure in findings.md appears in a named run's report or script output with the command that produced it. No figure pools groups. Every rate states its n and phrase count. Gated sits beside ungated. Rescues and gains sit beside the wrong-fire rate, never netted. The cost is labelled host-only. It is labelled TTS-only and provisional. It states each rate's resolution. It names which groups read above ~1 % gated, per adr-0009, without ruling. It neither declares R17 dead nor alive, nor picks T, nor claims a gain proven. | Agent: an agent that did not write the work reads findings.md against A7-A10's reports and the A2 script's output and this criterion, and reports each claim true or false. | no | §2 In 10; adr-0008; adr-0009; ruling 8 |

Done also holds kernel rule 4's Done term.

## 5. Open questions

1. How the per-partial cost is timed: inside the bridge's loop around the partial-result call, exposed for the harness, or another way that times the same call on and off. Settled by the builder. Any new bridge export is part of A16's ABI change.
2. The harness option's name, and whether the bridge switch is an init parameter or its own export. Settled by the builder. The bench flag is `--partial-words`, as A2 and A7-A10 name it.
3. Whether the gated and ungated rows share one table per group or sit in two tables side by side. Either meets A7-A10 if A11's script can read the ungated cells. Settled by the builder.
4. A partial word with no conf, or a judged-text token with no aligned confidence: the builder states the rule in the report and in A6's row.
5. Noted for the lock: the design's Status line puts the per-partial decoder cost on a Quest at the human check. The human's ruling "Internal only (Recommended)" moves that read to r17-runtime, so A17 here checks the switch-off path only.
6. Noted for the lock: the design's backlog row says this work "ends at the human's verdict and T". Per the human's ruling "Everything lands (Recommended)", the verdict is recorded in the trail after the findings and does not gate the landing. Only A17 holds it.

Look-list (not criteria): none.

## Dated note, 2026-12-04T08:10Z: the human's ruling on the BLOCKED

*The human's ruling, quoted in the build session: "1".* It answers `Planning~/features/r17-partial-words/blocked.md`, which found that with partial words on, vosk 0.3.45 takes a partial's text from its lagging lattice, so the delivered partial text changes, not only its JSON. Option 1 was chosen: gate the words-on stream as delivered. The text above is the original, kept word for word. Where it conflicts with this note, this note rules:

- §2 In 4: with the switch on, both paths deliver vosk's words-on partials, deduped on their `partial` text. Their texts may differ from the switch-off stream. `OnPartialResult` gets each delivered partial's text. With the switch off, nothing changes (A1).
- A3: the A2 script prints, per clip compared, whether the partial-text sequences off and on differ, and the non-empty partials delivered off and on. The findings page gives, per group, the non-empty partials judged with the switch off (that group's switch-off run) against with it on. Every final's text still equals between the two dumps.
- A5: with the switch on, each non-empty delivered partial carries `partial_result` whose words join to its text, no two consecutive delivered partials share a text, and the `OnPartialResult` texts equal the delivered texts. With it off, the partials carry no `partial_result`. The default is off.
- A7-A10: the gated and the ungated rows both come from the words-on stream. Each report's header says that the stream is the words-on one and that it lags the words-off one.
- A11: the ungated truth cells of the switch-off runs of the four groups, the r17-rescore commands run on this tree, equal r17-rescore's findings.
- A19: beside each gated rate, the page states that the words-on stream lags, with that group's non-empty partial counts off and on.
