# Landing note - r5-assembler

**Why.** The human's R5 pilot needs its pulled recordings turned into a corpus that the harness, the bench and the joined rig replay, with every take checked, one chosen take or a reported gap per (speaker, condition, prompt), pinned speech bounds with review, and the seal per speaker. This builds that desktop side before the recorder scene, and fixes the store's file contract the scene will write to.

**What changed.**
- `Tests~/Fixtures/R5-STORE.md`: the store's file contract (layout, session log header and take record, SHA-256 list, speaker-split list, review file, prompt list), the corpus manifest's keys, and the human's run order.
- `Tests~/Fixtures/prompts-pilot.json`: the pilot's 16 prompts, keyed by TTS file stem.
- `Tests~/Fixtures/assemble.py` (stdlib Python): store checks, chosen takes, the pinned detector `r5-energy-1` with its four flags, the review file, the seal, the manifest, the store pin and replay folder, the agreement report, the test store and `--self-check`.
- `JoinedInput.ReadManifest`: accepts `speaker`, `session`, `condition`, `take`, `reviewed` and a top-level `detector`, type-checked; the rig README's corpus section lists them.
- `Planning~/features/r5-assembler/prove.sh`: every Run proof A1-A12 in one rerunnable script.

**The exact lines.** `py Tests~/Fixtures/assemble.py D:/Workspace/VoXR-R5-store` assembles into `<store>/corpus/`; `--check-prompts`, `--make-test-store .scratch/r5/store`, `--self-check`, `--agreement D:/Workspace/VoXR-R5-store`; the harness and joined-rig lines are in R5-STORE.md, "The human's run order".

**Scope.** Desktop only; no Unity, no device. The scene, the tap, the rig's bootstrap by speaker and the 14 campaign phrases are other work.

**Trade-offs.**
- The detector's parameters are provisional (adr-0018), tuned on a synthetic store of padded TTS with a -60 dBFS floor: thresholdDb 12, minGapMs 400, minBurstMs 100, marginDb 20, floorPercentile 20. Human takes may move them; a change is an edit to the pinned value and prints what moved.
- The `bursts` flag fires on any count other than the prompt's, a superset of adr-0018's "more bursts".
- The recorder writes the SHA-256 list as each take closes; the assembler never writes the store.
- A reviewed bound survives a detector change.
- A refused run writes nothing, so an older `corpus/` from a good run stays beside the exit 2.

**What it could break.** The rig's reader now accepts five more case keys and one top-level key; unknown keys are still refused, the demo manifest's truth-check is 52/52, DocCheck 66/66.

**How it was proven.**
- `bash Planning~/features/r5-assembler/prove.sh`, rerun by the lead on an emptied `.scratch/r5`: PASS A1-A12, exit 0. That includes the desktop harness's baseline and dump on the store's replay folder (exit 0) and the joined rig with and without `--evaluate`.
- A13 was judged MET by an agent that did not write the work.
- The independent review gave NOT PASS on one blocking finding, a WAV outside a session folder's top level being ignored. It was fixed, and the fix was re-reviewed.
- `main` was taken in (the cross-command-sound-alike merge) and prove.sh rerun on the merged tree: PASS A1-A12, DocCheck 66/66.
- The project's full check, after the human lifted the Editor stop ("Yes"), on `0c8683c`: green, EditMode 255/255, PlayMode 934/934, host at rest; `meta_check.py`: PASS. The commit after it touches only this work's trail, landing note and write-up.

**Look-list.** The bench truth-check's per-clip result on the test store: 26 ok, 5 FAIL of 31. Two of the FAILs are crafted. Three are on unaltered takes and sit just outside the -40 dBFS end rule.

## Follow-ups

- The bench's truth-check refuses detector bounds on 3 of the test store's 29 unaltered takes (cease_fire in both sessions ends 36-54 ms before the last -40 dBFS sample; S01 fall_back ends 964 samples past it, 4 over the 960 tolerance), so `bench.sh` refuses a run on an R5 corpus manifest until the bench's truth rule accepts floor-relative human bounds.
