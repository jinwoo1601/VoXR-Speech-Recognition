---
type: requirements
work: cross-command-sound-alike
status: draft
locked: <set at G1: the date and the human's word, quoted>
sources:
  - Planning~/design-docs/cross-command-sound-alike/design.md (locked 2026-12-10, "lock it")
  - Planning~/design-docs/cross-command-sound-alike/decisions/adr-0013-exact-extraction-fallback.md
  - Planning~/design-docs/cross-command-sound-alike/decisions/adr-0014-said-twice-keeps-exact.md
  - memory~/items/sound-alike-matching-follow-up-1.md
  - Planning~/features/sound-alike-matching/landing.md
  - Planning~/features/cross-command-sound-alike/trail.md, rows 2026-12-10T09:20Z (the three settled decisions)
---

# Cross-command sound-alike requirements

## 1. Why

This work is for consumers of VoXR, the game developers whose players speak commands, and for their players. Sound-alike matching (PR #222, on by default) keeps the promise "where an exact match existed, it still wins" within one pattern, but not across commands in one utterance. A pattern's reading through a pair can take a word another command needed, so a command that fires with the switch off stops firing with it on. That is the item `sound-alike-matching-follow-up-1`: ruling R4 held the sound-alike landing for it ("Needs a design first", 2026-12-09), and the human named it at G0 on 2026-12-10 ("Cross command design as new work").

This work makes the parser also extract the utterance exactly, as with the switch off. It keeps that exact extraction whenever the extraction through pairs does not return every intent the exact one returns, exactly as many times (adr-0013, adr-0014). With the switch on, every intent the switch-off parse returns is then returned exactly as many times, so on by default can no longer cost a command that fires switched off (design, opening and What it delivers).

## 2. Scope

- In:
  - The exact extraction beside the extraction through pairs, with a trigger that never skips an utterance whose two extractions return different commands. The cheaper trigger is the build's.
  - The per-intent count comparison, after the parser's gates and bar. A whole extraction is kept, never spliced. Slot values are not compared.
  - The eager gate's hold for a buffer whose flush could fall back. A buffer that already falls back as it stands gets the exact extraction's verdict.
  - The fallback record in the parse, the Command Debug window and the session debug log (`schemaVersion` 6).
  - A seeded fuzz verb on the parser rig: random grammars whose vocabulary includes the pair words, and random utterances over them, as the sound-alike work's 120,000-utterance comparison did. It checks the invariant and measures fallbacks, dropped rescues, and eager commits later contradicted by a fallback. It can also write its utterances out for `--bench`.
  - Product docs: the KNOWN_LIMITATIONS entry "A sound-alike beside a number slot is read by a fixed rule, not by what was meant"; the command-recognition guide's "Sound-alike matching" section; `Documentation~/scoring.md` §4 sequential extraction and §6 eager-flush verdicts; a CHANGELOG `[Unreleased]` entry.
- Out:
  - Within-pattern shapes (a sound-alike at the start of a run; a required homophone literal right before a slot). They are unchanged by design.
  - The sound-alike landing's other two follow-ups: the `set ?for won {d} ?too to` twin-score mix, and `VoxrBatchTestRunner` / the Batch Test window ignoring the recogniser's declared pairs. Owner: later work the human names.
  - Commands fired by an earlier eager commit or an earlier result. They are not revisited.
  - Any change to the decoder grammar, scoring, the selection keys, the guards, the pairs, the switch or the four readings, and any new setting.
  - The release number. Owner: the human.
- Depends on: none. Sound-alike matching landed in PR #222.

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `TESTS` stands for `py "Planning~/host-run/host_run.py" EditMode PlayMode`. `STAGE <ref> <dir>` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" <ref> <dir> && (cd <dir> && dotnet build -v q --nologo)`. `CORPUS` is `cut -f2 "Planning~/features/coverage-in-selection/phase7-corpus.tsv"` (699 rows). `AB` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench-ab.sh"`. `FUZZ <seed>` stands for the staged WORKTREE rig's new fuzz verb, `dotnet run --no-build -- --fuzz 120000 --seed <seed>`. The verb's exact name and flags are the builder's; it compares the switch-on and switch-off parsers in one process. Each criterion is proven at G2 on the tree that lands.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Shape 1 fires as switched off. With `set heading {heading}` (heading a number slot exactly three words wide) and `to base now`, switch on, "set heading one two to base now" fires `to base now` at 0.6, and `set heading` does not fire. With heading one to three words wide, both fire, with heading = "one two". | Run: `TESTS` green, with a parser test for each width. | no | design, Dynamics and failure modes: Shape 1; adr-0013 |
| A2 | Shape 2 fires as switched off. With `go now ?to` and `two ahead now`, "go two ahead now" fires `two ahead now` at 1.0, and `go now` does not fire. `wait ?for` beside `four stop`, heard "wait four stop", still fires both. | Run: `TESTS` green, with those parser tests. | no | design, Dynamics and failure modes: Shape 2; adr-0013 |
| A3 | Said twice keeps the exact extraction. With `set {b}` (b one or two words wide) and `switch to weapons`, "set to three set three" parses to `set` once, with b = "three". Through the recogniser, with its debounce, `set` fires once with b = "three". | Run: `TESTS` green, with a parser test and a recogniser test. | no | design, Dynamics and failure modes: Shape 3; adr-0014 |
| A4 | Rescues stand. Issue #219's "range to track one to four four" and "range to track one to zero one" (track exactly four words wide, no twin) still fire with "one two four four" and "one two zero one". An intent the exact extraction does not return is free: with a fragment of a different intent ahead of a later command, the extraction through pairs is kept. Where both extractions return an intent equally often with different slot values, the values through pairs are kept. | Run: `TESTS` green, with a test for each. | no | design, The model: The comparison counts intents, Values are not compared |
| A5 | A mixed utterance falls back whole. An utterance holding #219's range words and shape 1's words gives exactly the switch-off parse: the range rescue is silent and `to base now` fires. | Run: `TESTS` green, with that test. | no | design, Dynamics and failure modes: A rescue lost in a mixed utterance |
| A6 | What is kept is a whole extraction. On each fallback in A1, A2, A3 and A5, the result's commands, order, scores and slot values equal the switch-off parser's on the same utterance, and no substitutions are listed. | Run: `TESTS` green, with equality asserted against a switch-off parser. | no | design, The model: What is kept is a whole extraction |
| A7 | Within-pattern shapes are untouched. "set heading to five" (heading one to three words wide, "to" in another pattern) fires heading "two five". "close two three clicks" on `close to {range} clicks` gives range "three" at 1.0; on `close ?to {range} clicks` it gives "two three". Every existing test keeps its expected values. | Run: `TESTS` green, with the existing suite unchanged in its expected values. | no | design, Dynamics and failure modes: Within-pattern shapes untouched; Boundaries: Does not change |
| A8 | The invariant holds. Over `FUZZ 7` and `FUZZ 11` (120,000 utterances each), the verb reports 0 utterances where an intent the switch-off parse returns is returned a different number of times with the switch on, and 0 utterances where the trigger skipped the exact extraction while the two extractions return different commands. | Run: `STAGE WORKTREE .scratch/cc/wt`, then `FUZZ 7` and `FUZZ 11`; both counts print 0, and each run exits 0. | no | design, The model: The invariant it gives, When the exact extraction runs |
| A9 | How often a fallback drops a rescue is measured. The same runs report the number of fallbacks, and the number of those where the extraction through pairs returned an intent the exact one lacked. Both figures, per seed, go in the landing note. No bar is set. | Run: A8's runs, with the figures recorded. | no | design, Dynamics and failure modes: A rescue lost in a mixed utterance; Status and open items; trail 2026-12-10T09:20Z |
| A10 | The eager gate holds shape 1. With A1's grammar and the switch on, the eager verdict on the buffer "set heading one two to" is not Commit. Through the recogniser with `eagerFlushOnCompleteMatch` on, words arriving as "set heading one two to" then "base now" fire `to base now` and not `set heading`. A buffer that already falls back as it stands gets the switch-off parser's eager verdict. | Run: `TESTS` green, with a parser eager test, a recogniser test, and a test of a buffer that falls back as it stands. | no | design, The model: The eager gate |
| A11 | The eager gate only holds more. With the switch on in both rigs, every `--prefix-verdicts` row over `CORPUS` that differs between main and this tree is either a Commit on main that is not a Commit here, or a buffer that falls back as it stands and now shows the WORKTREE rig's `--sound-alike off` verdict. Over `FUZZ 7`, every switch-on Commit on a prefix names the command, slot values and span that the switch-on flush of that same prefix fires first (0 violations, `Documentation~/scoring.md` §3). The fuzz also reports how many prefix Commits whose winner took a pair are followed, in the whole utterance, by a fallback that drops that command; the figure goes in the landing note. | Run: `STAGE main .scratch/cc/main` and the WORKTREE rig from A8; `--prefix-verdicts` over `CORPUS` in each, then `FUZZ 7`, as stated. Agent: an agent that did not write the code judges, from the diff and the design, that the hold condition covers the known case (a pair-taken word at the end of the winner's span that, read exactly, can start an active pattern) and errs toward holding. | no | design, The model: The eager gate; trail 2026-12-10T09:20Z |
| A12 | Switch off is unchanged. | Run: the `CORPUS` replays through the main rig and the WORKTREE rig, both with `--sound-alike off`, `cmp` equal, and the same holds for `--prefix-verdicts`. | no | design, The model: Switch off |
| A13 | Switch on adds no wrong fire on VoXR's corpus. Every row whose output differs between main and this tree, switch on, is listed in the landing note, and each equals the WORKTREE rig's switch-off output for that row. | Run: the diff of the main and WORKTREE `CORPUS` replays, switch on, checked row by row against the WORKTREE rig's `--sound-alike off` replay. | no | design, What it delivers |
| A14 | Switch on adds no wrong fire on the audio bench. | Run: `AB --a "--ref main" --b "--ref WORKTREE" --out .scratch/cc/ab` and `AB --a "--ref main" --b "--ref WORKTREE" --condition grid --seed 7 --out .scratch/cc/ab-grid` each exit 0. Each `ab-report.md` shows `b flips` none, and B's false fires on the negative set are no more than A's. | no | adr-0013 |
| A15 | A fallback is recorded. When the exact extraction is kept, the parse records that it fell back, and each intent whose count differed with its count in each extraction. The session debug log entry carries that record only on a fallback, its attempts are the kept extraction's, and `schemaVersion` is 6, with its test retargeted. The Command Debug window shows the fallback and the intents. | Run: `TESTS` green, with an EditMode test for the log record, the schema version and the window. | no | design, The model: Debug record; trail 2026-12-10T09:20Z |
| A16 | Nothing native moves. | Run: `git diff --stat main...HEAD -- NativeBridge~ Tests~/Fixtures/audio` prints nothing. | no | design, Boundaries: Does not change |
| A17 | Published scoring numbers still hold. | Run: the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. | no | design, Boundaries: Does not change |
| A18 | Parse cost is measured. No budget is set. | Run: Release `--bench` over `CORPUS` and over `FUZZ 7`'s written-out utterances, in the main rig and in the WORKTREE rig with the switch on and off. Per-utterance time and allocation figures go in the landing note beside the sound-alike reference (Release µs per utterance: main 17.2, off 19.0, on 22.3). The existing zero-allocation poll-path tests stay green under `TESTS`. | no | design, Dynamics and failure modes: Cost |
| A19 | Docs are written with the work. In the KNOWN_LIMITATIONS entry, the three cross-command bullets (shape 1, shape 2, and the said-twice form of the earlier-fragment bullet) no longer describe live behaviour, and the two within-pattern bullets stay. What remains is documented: the fragment-of-a-different-intent form, and the rescue lost in a mixed utterance. The guide's sound-alike section, `scoring.md` §4 and §6, and CHANGELOG `[Unreleased]` describe the fallback, the invariant, the eager hold and the fallback record. | Agent: an agent that did not write the work judges the product docs against the design and the diff, for accuracy and completeness. | no | design, What it delivers; Status and open items: Product docs; adr-0014, Consequences |
| A20 | The project's full check is green on the tree that lands. | Run: `py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`, green. On a Runtime change it runs the Samples~ compile gate. | no | the project's `CLAUDE.md`, Verification: Full check |

No criterion is on the project's hold-list: the work has no on-device mic or lifecycle behaviour, no native-bridge change, no re-pin of `NativeBridge~/harness/expectations.json` and no new TTS voice.

Done also holds kernel rule 4's Done term.

## 5. Open questions

Each is settled by the builder by trying.

- The cheaper trigger. It is constrained by A8: it never skips an utterance whose two extractions return different commands.
- The eager gate's exact hold condition, erring toward holding (A10, A11).
- The names of the fallback record's fields, and of the fuzz verb and its flags.
- Where in the docs the fragment-of-a-different-intent form and the mixed-utterance cost are written.
- No product or taste call remains open.
