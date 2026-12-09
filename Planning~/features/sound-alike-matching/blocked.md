# BLOCKED: sound-alike-matching

The build is code-complete at 6bd2fab on `worktree-sound-alike-matching`. Two things stop it from reaching G2: the Unity host is held, and four questions need your ruling. Each ruling would edit an existing test's expectation or go beyond the locked text, so the build stopped rather than decide them itself. No pull request is open yet, because the landing runs the full check first and the full check needs the host.

## 1. The host is held (your recovery)

`D:\Workspace\VoXR TestGround\Temp\UnityLockfile` (0 bytes) is still there at 08:12Z, and no Unity process is running. A host run whose test assembly failed to compile left it behind; the compile error was in a new test and was fixed in 7740d2e. Clearing the file is recipe step 5 (`Planning~/verification-recipe.md` line 20). That is the human's recovery, and the file sits outside the work's tree.

Until the file is cleared, nothing can run the TESTS clause of A1-A16 and A19, or A21's full check.

The last Unity run was at 7740d2e, before the matcher rework: EditMode 252/252/0/0 and PlayMode 876/875/1/0. The one failure is the test in ruling R1. Since then, the parser tests have run in an NUnitLite runner that compiles the tree's real test files against the staged parser. At 6bd2fab it reports 431 tests in the editor build: 335 passed, 0 failed and 96 inconclusive, because LogAssert is stubbed. That is evidence, not the proof A1-A16 name.

## 2. Rulings needed

**R1. The existing test `SiblingWarning_DemoGrammar_WarnsOnlyOnTheReachableTie` fails.** A16 makes the construction-time output list the live pairs. The demo grammar has two→to and to→two live, so the output now carries one information line (`Debug.Log`), and the test's `LogAssert.NoUnexpectedReceived()` trips on it. A11 locks "the full existing suite unchanged in its expected values", and the owner's edit was refused.
- Recommended: add one `LogAssert.Expect(LogType.Log, ...)` for that line. The test's warning assertions stay as they are.
- Alternative: keep the live set out of the console and show it in the debug window only. That leaves A16's "validation output" clause unmet.

**R2. Session-log `schemaVersion`.** Every attempt gains `substitutions`, but `SchemaVersion` is still 4. The doc comment on `SchemaVersion_IsFour` says a shape change must bump the version and retarget the test, and calls that "what the test is FOR". Retargeting the test changes an existing expected value.
- Recommended: bump to 5, rename the test `SchemaVersion_IsFive`, and update the docs' schema mention.
- Alternative: keep 4, since the field is additive. The docs claim no bump today.

**R3. A2 against guard (a), on the survey C1 row `close two fire`.** A2 says every C1 transcript fires. Guard (a) (A4 and the design) never lets a lone sound-alike be a number. The row stays unfired and is pinned by `A2_C1_CloseTwoFire_DoesNotFire_GuardAKeepsALoneSoundAlikeOut`. A reading that dropped the required "to" could make it fire as range "two five", but that is a wrong digit, so the build rejected it (trail 06:13Z).
- Recommended: guard (a) stands. Read A2 as every C1 transcript except this one.
- Alternative: relax guard (a) for this shape and accept wrong-digit risk.

**R4. Matches across commands.** Within one pattern, switching on never scores lower than switching off. A fuzz of 120,000 utterances found 0 candidates that score lower, and no fire lost within a pattern. Across commands in one utterance, a few shapes still change the outcome. KNOWN_LIMITATIONS.md names each one, observed on the rig:
- With `set heading {h}` exactly 3 words wide, "set heading one two to base now" reads h = "one two two" and `to base now` stops firing.
- An optional literal that ends its pattern takes the next command's first word: "go two ahead now" fires `go now ?to`.
- A command said twice, or an earlier fragment matched through a pair, wins on the earlier start. The fuzz found 28 of 120,000 such rows, and none of them stops a command that fires with the switch off.

No locked guard covers these shapes.
- Recommended: accept and document them, as now.
- Alternative: a new cross-command rule, which needs a design.

## 3. Look-list (design-accepted, documented)

- **Slot start.** "set heading to five" fires heading "two five" at 1.000. Switched off it scores 0.200 and does not fire. This is the design's slot-start rule, and no twin could produce this value.
- **Twin parity has gaps.** Two shapes are left untried and documented. One is pairs in one number run but not another. The other is required-literal pairs with optional literals and runs exact, where `set ?for won {d} ?too to` heard as "set one one to" scores 0.78 and its twin scores 1.0. So the twin-pruning advice tells consumers to measure first.
- **The matcher rework.** The review found guard (b)'s single-element look-ahead lost exact matches. Two look-ahead fixes then failed the same gate in opposite directions, so the build dropped look-ahead altogether. Each pattern that takes a pair is now also matched in up to three other readings: exact, optional literals exact, and number runs exact. The highest score wins, and the reading with fewer pairs wins a tie. Guard (b) is back to its locked text. Trail rows 02:29Z to 08:12Z have the details.
- **Cost.** The rig's Release `--bench` over CORPUS gives main 17.2 µs, switched off 19.0 µs and switched on 22.3 µs per utterance, at 488 B per utterance in every arm. The 0.4 µs switched-off gap against ce12cf6 is not explained.

## What is proven at 6bd2fab

- **A11:** the switched-off replay and the prefix verdicts are cmp-equal to main.
- **A12:** 0 rows differ, because no CORPUS row holds a pair word.
- **A13** (at ce12cf6, whose parser differs from 6bd2fab only in the fourth reading, which no bench clip triggers): no b flips, and false fires are 0 against 0. It is re-run at the landing.
- **A17:** nothing native moved.
- **A18:** DocCheck passes 66/66.
- **A19:** the bench is recorded.
- **A20:** the docs were judged once. The changes made since then are re-reviewed with the rulings.
- **meta_check:** PASS.

## To go on

Clear the host per recipe step 5, then rule R1-R4; one word each is enough. The build then applies the rulings, runs one independent review of the matcher rework and the rulings, runs TESTS and the full check, re-runs A13 and A19, writes the landing note, and opens the pull request.
