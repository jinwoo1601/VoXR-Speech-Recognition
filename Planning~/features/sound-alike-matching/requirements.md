---
type: requirements
work: sound-alike-matching
status: draft
locked: <set at G1: the date and the human's word, quoted>
sources:
  - Planning~/design-docs/sound-alike-matching/design.md (locked 2026-12-09, "Lock it")
  - Planning~/design-docs/sound-alike-matching/decisions/adr-0010-built-in-pairs-homophones-only.md
  - Planning~/design-docs/sound-alike-matching/decisions/adr-0011-consumer-adds-and-removes-pairs.md
  - Planning~/design-docs/sound-alike-matching/decisions/adr-0012-on-by-default-with-switch.md
  - Planning~/features/issue-219-two-as-to/homophone-survey.md
  - Planning~/features/sound-alike-matching/trail.md, row 2026-12-09T00:53Z (the human's ruling on where a consumer declares pairs)
---

# Sound-alike matching requirements

## 1. Why

This work is for consumers of VoXR, the game developers whose players speak commands, and for their players. VoXR's grammar decoder swaps a word for a grammar sound-alike, and VoXR's matcher compares words exactly. That fails in two ways. First, a digit inside a number slot can be heard as "to", "full", "fire" or "on", and the command silently fails. Issue #219's "range to track one to four four" was silent on 4 of 4 tries, and The Long Burn has 13 such live utterances. No consumer can patch this, because a number slot's words come from the decoder. Second, a literal can be heard as its digit ("to" as "two"), and it fires only through a hand-written twin pattern: in The Long Burn, 36 of 106 to/two fires came through a twin.

This work makes the matcher accept a heard word as the written word it sounds like, on pattern literals and inside number slots. It does not change what the decoder hears: the grammar sent to the decoder is unchanged (design, opening and Boundaries).

## 2. Scope

- In:
  - The built-in pair table: true homophones only, both ways: two↔to, two↔too, to↔too, four↔for, four↔fore, for↔fore, one↔won, eight↔ate (adr-0010).
  - Pairs a consumer adds and built-in pairs a consumer switches off, each a directed pair, declared on the recogniser (the ruling below; adr-0011).
  - The on/off switch, on by default (adr-0012).
  - The live-pair set, worked out on every grammar build.
  - Matching on the literal side and the number-slot side, with guards (a), (b) and (c) and the slot-start case.
  - Slot values normalised to digit words.
  - Score parity with a hand-written twin, and the fewer-substitutions tie-break.
  - One shared word-equivalence predicate across every structural word check.
  - The live set shown in the Command Debug window and in the parser's construction-time validation report.
  - The redundant-twin note in that report.
  - The substitution record in the session debug log.
  - Product docs: the slot-value contract; the two KNOWN_LIMITATIONS entries `"to" misrecognised as "two"` and `"two" consistently scores low confidence`; the command-recognition guide; the recogniser API page.
  - A CHANGELOG `[Unreleased]` entry that calls out the on-by-default behaviour change.
- Out:
  - Proof against The Long Burn's grammar with its twins removed. It needs issue #208 or The Long Burn's own copy of the rig. Owner: the human and the consumer.
  - Pruning The Long Burn's twins. Owner: the consumer.
  - The release number. Owner: the human.
  - Not aimed at (design, Boundaries): retired-phrase snapping (survey class C4), the "two" confidence quirk of about 0.5, non-digit confusions such as port/report, and enumerated slots.
  - Rejected in the design: decoder n-best alternatives and digit-pair grammar phrases.
  - Any change to the grammar sent to the decoder, the decoder, the native bridge, confidence, score weights or thresholds.
- Depends on: none.

**The ruling on where a consumer declares pairs.** 2026-12-09, the human: "On the recogniser (Recommended)". As ruled: `VoxrCommandRecogniser` gets two inspector lists beside the on/off switch, one for pairs added and one for built-in pairs switched off. Each entry is a directed (written word, heard word) pair. A public method sets the same from code. `VoxrCommandParser` takes them as a constructor argument.

## 4. Acceptance criteria

Each criterion names its proof. Run: a command, test, measurement or render check, written out. Agent: judged by an agent that did not make the work. Human: only where the project's hold-list covers the criterion, and marked held.

All commands run from the tree's root in Git Bash. `TESTS` stands for `py "Planning~/host-run/host_run.py" EditMode PlayMode`. `STAGE <ref> <dir>` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" <ref> <dir> && (cd <dir> && dotnet build -v q --nologo)`. `CORPUS` is `cut -f2 "Planning~/features/coverage-in-selection/phase7-corpus.tsv"` (699 rows). `AB` stands for `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/bench-ab.sh"`. Each criterion is proven at G2 on the tree that lands.

| # | Criterion | Proof | Held | Source |
|---|---|---|---|---|
| A1 | Issue #219 fires with no consumer change. On a test grammar holding `range to track {track}`, with `track` a number slot of min and max width 4 and no twin pattern, and built-in pairs only: the parsed text "range to track one to four four" fires with track value "one two four four", and "range to track one to zero one" fires with "one two zero one". | Run: `TESTS` green, with a parser test for each of the two transcripts. | no | design, What it delivers; The model: Number-slot side; adr-0010 |
| A2 | Every C1 transcript in the survey matches once The Long Burn's near pairs are added. On a test grammar that reproduces each C1 utterance's pattern and slot widths, with the consumer pairs four→full, full→four, four→forward, five→fire and one→on added, each C1 transcript (homophone-survey.md, C1 table) fires the intended command with its digits normalised. This includes the slot-start case "heading one three five minus forward zero". Without those added pairs, the near-sound-alike transcripts still do not fire. | Run: `TESTS` green, with one parser test per C1 transcript in both configurations. | no | design, The model: Consumer pairs, Slot start; What it delivers; survey C1 |
| A3 | The literal side replaces twins. Each survey C2 transcript (a literal "to" heard as "two", and the like) fires its command on a grammar without the twin pattern. With the twin kept, the same transcript fires the twin: the exact match wins the tie. | Run: `TESTS` green, with a test for each case. | no | design, The model: Literal side, Tie-break; survey C2 |
| A4 | Guard (a): a heard sound-alike becomes a digit only next to a true digit word in the same run. A run of sound-alikes alone, or a lone "to", is never a number. | Run: `TESTS` green, with tests for "to" alone, "to to", and "to" before and after a digit. | no | design, The model: Guard (a) |
| A5 | Guard (b): with "set {a} to {b}" (number slots), "set one to four" gives a = "one" and b = "four". | Run: `TESTS` green, with that test. | no | design, The model: Guard (b) |
| A6 | Guard (c): the slot's max width caps the run, and sound-alikes count toward its min and max width. | Run: `TESTS` green, with a test of a run that would exceed max width only through a sound-alike. | no | design, The model: Guard (c) |
| A7 | The slot value comes back normalised to digit words and parses with the existing digit parser. The raw text and the per-word list keep what was heard. | Run: `TESTS` green, with tests of the value, the raw text and the per-word list. | no | design, The model: Value |
| A8 | A sound-alike match scores exactly what the same utterance scores against a hand-written twin. When two candidates tie on every existing comparator key, the one with fewer substitutions wins. No existing ordering changes. | Run: `TESTS` green, with score equality asserted to the float and the twin-vs-original tie tested; and A12's corpus A/B. | no | design, The model: Scoring, Tie-break |
| A9 | Every structural word check uses the same equivalence: pattern start words, the eager gate's prefix and terminal checks, sibling-prefix checks, slot start and slot extension. A pattern that can start with "to" can start with "two". The eager gate gives the same verdict on a buffer holding a sound-alike as on its exact form. The landing note lists the call sites. | Run: `TESTS` green, with an eager-commit test for each check named. Agent: an agent that did not write the code confirms from the diff that no word comparison in the parser bypasses the predicate. | no | design, The model: One predicate everywhere |
| A10 | A pair is live only when both its words are in the active grammar. Switching command sets rebuilds the live set. A built-in pair whose words are not both in the grammar has no effect. | Run: `TESTS` green, including a test that switches command sets. | no | design, The model: Live pairs |
| A11 | With the switch off, matching is exact and gives today's results. | Run: `STAGE main .scratch/sa/main` and `STAGE WORKTREE .scratch/sa/off`. Pipe `CORPUS` into each staged rig's default replay (`dotnet run --no-build`), the WORKTREE arm with sound-alike matching switched off (the build adds a rig argument for it, e.g. `--sound-alike off`). The two outputs `cmp` equal, and the same holds for `--prefix-verdicts`. Also `TESTS` green, with the full existing suite unchanged in its expected values. | no | design, The model: Switch off; adr-0012 |
| A12 | On by default adds no wrong fire on VoXR's own parser corpus. Every row whose output differs between main and this tree is listed in the landing note with both outputs. None changes a fired command to a different intent or to different slot values. Each differing row is a gain: before, it gave nothing or a lower-scoring match. | Run: the rigs staged as in A11, the WORKTREE arm run with the switch on (the default); the diff of the two replays over `CORPUS`. | no | adr-0012, Consequences; design, Dynamics and failure modes: Behaviour change on update |
| A13 | On by default adds no wrong fire on the audio bench. | Run: `AB --a "--ref main" --b "--ref WORKTREE" --out .scratch/sa/ab` and `AB --a "--ref main" --b "--ref WORKTREE" --condition grid --seed 7 --out .scratch/sa/ab-grid` each exit 0. Each `ab-report.md` shows `b flips` none, and B's false fires on the negative set are no more than A's. | no | adr-0012; design, Dynamics and failure modes: False accepts |
| A14 | Consumer pairs are declared on the recogniser. The recogniser inspector shows the on/off switch (on by default), a list of pairs added and a list of built-in pairs switched off, each entry a directed written/heard pair. A public method sets the same from code and takes effect on the next parser build. `VoxrCommandParser` takes them as a constructor argument. A switched-off built-in pair stops matching in that direction only. | Run: `TESTS` green, with tests through the inspector path, the code path and the parser constructor. | no | the ruling, 2026-12-09, "On the recogniser (Recommended)"; adr-0011; adr-0012 |
| A15 | Bad declarations are reported, not thrown. Each of these logs a warning at configure naming the entry, and the entry is ignored: a declared pair with an empty or whitespace word, a word holding a space, both words the same, or an uppercase word; and switching off a pair that is not built in. | Run: `TESTS` green, with a `LogAssert` test for each case. | no | adr-0011, Consequences; the ruling |
| A16 | The live pair set shows in the Command Debug window and in the parser's construction-time validation output. The validation output notes, as information and never as an error, a pattern that differs from a sibling pattern of the same command only by a live pair. Each substitution is recorded on its attempt in the session debug log, with heard word, written word and position. | Run: `TESTS` green, with an EditMode test for each. | no | design, The model: Live pairs, Redundant twins, Debug record; adr-0011 |
| A17 | Nothing native moves. | Run: `git diff --stat main...HEAD -- NativeBridge~ Tests~/Fixtures/audio` prints nothing, so `expectations.json` is untouched and the desktop harness is not triggered. | no | design, Boundaries: Does not change |
| A18 | Published scoring numbers still hold. | Run: the recipe's DocCheck, `env -u MSYS_NO_PATHCONV bash "Planning~/features/coverage-in-selection/ab-rig/stage.sh" WORKTREE .scratch/doccheck && (cd .scratch/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck)`, exits 0, prints no line starting `FAIL`, and closes `<n>/<n> doc claims verified against the real parser.` with both numbers equal. Any doc number the work moves is updated in that doc with it. | no | design, The model: Scoring; Boundaries: Does not change |
| A19 | Parse cost is measured. No budget is set; the design sets none. | Run: the rig's `--bench` over `CORPUS`, in the rig staged from main and in the one staged from this tree; both arms' per-utterance time and allocation figures are recorded in the landing note. The existing zero-allocation poll-path tests stay green under `TESTS`. | no | design (sets no cost budget) |
| A20 | Docs are written with the work. The slot-value contract reads "as spoken, with sound-alikes normalised to their digits". The two KNOWN_LIMITATIONS entries say what sound-alike matching now covers and what it leaves. The command-recognition guide explains the table, live pairs, the guards, the switch, adding and switching off pairs, and the four decisions the design puts to the consumer. The recogniser API page lists the new members. CHANGELOG `[Unreleased]` calls out the on-by-default behaviour change. | Agent: an agent that did not write the work judges the product docs against the design and the diff, for accuracy and completeness. | no | design, The model: Value; The decisions it puts to whoever drives it; Status and open items: Product docs, Version |
| A21 | Public samples still compile, and nothing public is removed. | Run: the project's full check, `py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`, green on the tree that lands. On a Runtime change it runs the Samples~ compile gate. | no | the project's `CLAUDE.md`, Verification: Full check |

No criterion is on the project's hold-list: the work has no on-device mic or lifecycle behaviour, no native-bridge change, no re-pin of `NativeBridge~/harness/expectations.json` and no new TTS voice.

Done also holds kernel rule 4's Done term.

## 5. Open questions

Each is settled by the builder by trying.

- Where the fewer-substitutions key sits among the comparator's keys. It is constrained to sit after every existing key (design, Status and open items).
- The names of the switch, the two lists, the pair type and the public method. They are the builder's, consistent with the recogniser's existing naming.
- No product or taste call remains open.
