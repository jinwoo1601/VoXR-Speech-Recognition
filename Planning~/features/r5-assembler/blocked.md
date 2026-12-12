# BLOCKED - r5-assembler

**Why it stops.** The work is built, proven and reviewed. What is left is the landing's last step: the project's full check, `py "Planning~/host-run/full_check.py" --base main && python3 "D:/Workspace/harness/plugins/harness-unity/scripts/meta_check.py" --base main`, run on the pull request's head. `full_check.py` runs binding 1 through `host_run.py`, which drives the Unity Editor on the host `D:\Workspace\VoXR TestGround`. The requirements, section 2, carry the human's standing instruction: "start it. tell it to stop right before it needs unity editor open, since i am working on another project which has the editor open". So the build stops here, at ready, and runs nothing that drives Unity.

**Where it stands.**
- Branch `worktree-r5-assembler`, pushed; draft pull request named in the trail's last rows.
- Every acceptance criterion is proven by its named proof. A1-A12: `bash Planning~/features/r5-assembler/prove.sh` exits 0 with PASS on each, rerun by the lead after the last code change. A13: an agent that did not write the work judged it MET.
- The independent review gave NOT PASS on one blocking finding, a stray WAV outside a session folder's top level being ignored. It was fixed in `0dca535`, and the re-review of that fix gave PASS.
- `meta_check.py --base main`: PASS (18 changed paths). It is the full check's second half, and needs no Unity.
- No criterion is on the hold-list.

**What the full check will run on this diff.** Binding 1, the EditMode and PlayMode suites through `host_run.py`. No `NativeBridge~/` source, `Runtime/` or `Samples~/` file changed, so bindings 2 and 3 do not run. The diff changes no Unity-compiled code: `Tests~/Fixtures/` gains a Python script, a JSON file and a Markdown page. The rig under `Planning~/` is outside Unity.

**To finish.** When the Editor is free, run the full check above on the pull request's head from this tree's root. If it is green, the human merges the pull request on GitHub. If it is red, the build goes on after the human's ruling, recorded in the trail as a `ruling` row.

**Resolved 2026-12-10T23:46Z.** The human lifted the stop ("Yes"); the full check ran green on `0c8683c`. See the trail.
