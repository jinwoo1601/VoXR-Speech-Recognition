# BLOCKED - cross-command-sound-alike

2026-12-10. The build is complete up to this point and stops at a contradiction in the locked requirements. A7 says every existing test keeps its expected values. A10 says a buffer that falls back as it stands gets the switch-off parser's eager verdict. Two existing tests sit where they collide. The build may not edit the goal (contract term 1), so it needs the human's ruling.

## Where things stand

- Code is on branch `worktree-cross-command-sound-alike`: 676f0ad (fallback and eager hold), bc93e63 (debug record, schema 6), 2bb490b (the rig's `--fuzz` verb). The branch is not pushed.
- Full test run on 2bb490b: EditMode 255/255 green. PlayMode 930 with 928 passed and 2 failed, the two tests below.
- Fuzz, 120,000 utterances per seed. Every must-be-0 count is 0 on seeds 7 and 11: invariant (gated, see ruling 2), trigger skips, whole-extraction mismatches, lean-count disagreements, and eager violations. The fallback counts are 7,868 and 7,691, of which 2,542 and 2,469 dropped a rescue.
- VoXR's 699-row corpus. The replays with the switch off match main byte for byte, and so do the prefix verdicts (A12). With the switch on, 0 replay rows and 0 prefix-verdict rows differ from main (A11 corpus part, A13).
- A16 prints nothing. The DocCheck reads 66/66 with no FAIL (A17).
- Not yet run: the audio bench (A14), the cost bench (A18), the product docs (A19), the independent review, and the full check (A20).

## Ruling 1 (needed): A7 against A10

The two tests are in `Tests~/Runtime/VoxrSoundAlikeMatchingTests.cs`:

- `A9_PrefixCheck_ALiteralComparesAsItsSoundAlike`, with `go two` beside `go to base`, on the buffer "go to". Read through the pair, `go two` wins at 1.0, and the test expects `HoldExtendable`. Read exactly, `go to base` wins at 0.67. That is an intent the extraction through pairs does not return, so the buffer falls back as it stands. Its flush fires `go to base`, as it does with the switch off, and the switch-off verdict is `None`.
- `A9_SlotStartCheck_ANumberSlotCanStartOnTheWordALiteralIsHeardAs`, with `call to` beside `call {n} now`, on the buffer "call two". Here `call to` wins at 1.0 through the pair, and `call {n} now` wins at 0.67 exactly. The flush fires `call {n} now`. The verdict goes from `HoldExtendable` to `None`.

Both are cross-command shapes, two intents in one buffer. A7's source is "Within-pattern shapes untouched", but its text covers every existing test. The other assertions in both tests still pass.

Options:

- **(A) A10 governs (recommended).** Retarget those two assertions to `None`, with a comment naming this ruling. The eager gate then stays consistent with the flush (`scoring.md` §3): a `HoldExtendable` on these buffers describes a winner the flush no longer fires. The cost is that the wait on these two buffers grows from `prefixHoldSeconds` to the full `bufferWindow`. That changes nothing at the shipped default, where `prefixHoldSeconds` is 0.
- **(B) A7 governs.** A buffer that falls back as it stands takes the switch-off verdict only when the verdict through pairs is `Commit`, and otherwise keeps it. That changes A10's third clause and A11's diff rule, which both say "the switch-off verdict".

## Ruling 2 (confirm): what the comparison counts

The build counts, per intent, the commands each extraction returns that score at or above the recogniser's `minScore`. The parser receives it at every build. Admission and the leading-required-miss bar are applied first. This is how the build reads "after the parser's gates and bar" (requirements §2; design, "The comparison counts intents"). The trail's 10:47Z row had read it as admission and the bar only, without `minScore`, and the build measured that reading before rejecting it:

| Seed 7, 120,000 utterances | Every returned command counted | Commands at or above `minScore` (built) |
|---|---|---|
| Fallbacks | 13,185 | 7,868 |
| Fallbacks that dropped a rescue | 4,121 | 2,542 |
| Utterances where switch on fires fewer of an intent than switch off (count at or above 0.6) | 207 | 0 |
| Existing tests failing | 9 | 2 (ruling 1) |

Counting every returned command lets a below-gate fragment in the exact extraction force a fallback. An example is `full stop` at 0.5 in "range to track one full zero four", which costs the #219 rescue there. It also still loses fired commands, because two counts can be equal while one command sits below the gate. Counting at `minScore` gives 0 for "fires fewer" by construction.

The cost is A8's literal reading. Counted on every returned command, the parse-level figure is 7,236 on seed 7 and 7,544 on seed 11. A8's must-be-0 figure is therefore measured at the gated level. A second cost is that a `minScore` changed in the Inspector during Play Mode reaches this comparison only at the next parser build. `minConfidence` is not counted, because the parser never sees it.

If you rule for the parse-level reading instead, two guards in `ExtractInternal` and `CountExtraction` go, and so do 7 more existing tests (A7).

## Not a ruling, for your information: the eager hold's figure (A11)

Of the prefix Commits whose winner took a pair, 429 of 1,927 on seed 7 and 476 of 1,858 on seed 11 are followed, in the whole utterance, by a fallback that drops that command. On seed 7, 286 of the 429 are the said-twice shape with the repeat arriving after the commit, and 70 are rescues that later words make fall back. Without the hold, the figure is 866 of 3,703.

The alternative is to hold every Commit whose winner took a pair. That brings the figure to 0, and 3.6% of Commits (1,927 of 53,705) would wait for the flush. It would also change an existing test's expected value: `A19_ThePollPathStaysAllocationFreeThroughALiteralSubstitution` asserts `Commit` on "switch two weapons". That is the same A7 collision, so the build keeps the narrower hold unless you say otherwise.

## After the ruling

The build goes on: it applies ruling 1, runs A14, A18 and A19, gets the independent review, runs the full check, writes the landing note, pushes the branch and opens the pull request.

---

# BLOCKED again, 2026-12-11 (local): the full check stopped on the host

Rulings 1 and 2 above were given ("A10 wins, and count at minScore") and the build went on to the end. Pull request https://github.com/jinwoo1601/VoXR-Speech-Recognition/pull/227 is open, with head cd4810f. Every criterion but A20 is proven (landing.md).

The full check on cd4810f (`py "Planning~/host-run/full_check.py" --base main`, log in `.scratch/cc/fullcheck.log`) stopped with host_run exit 3:

- EditMode: 255/255, green, wall 50 s. Earlier runs took 23 s.
- PlayMode: `not green — timeout 360s`. Earlier full runs on the same code took 146 s.
- `stop: PlayMode Unity killed after timeout 360s; D:/Workspace/VoXR TestGround/Temp/UnityLockfile present — pre-run bytes in D:/Workspace/VoXR-Speech-Recognition/.scratch/host-lock/rest/`; `host status: unchanged`.

After the stop, another Unity.exe (PID 26144, window "Opening project...") was running. This build did not start it. Its load fits the doubled EditMode time, and it may be what holds the TestGround `Temp/UnityLockfile`. The tree's `Tests~` is back in place and `git status` is clean.

Exit 3 is a stop for the human, and recovery is the human's (the verification recipe, binding 1, step 5). The build changes nothing on the host.

What would let it go on:
- With no Unity on TestGround running, check or apply recipe step 5's recovery. Then say to re-run the full check. The build re-runs it on cd4810f, and on green it sends FINISHED for the open pull request.
- If you would rather run the full check yourself, its green result on cd4810f is what A20 asks for.
