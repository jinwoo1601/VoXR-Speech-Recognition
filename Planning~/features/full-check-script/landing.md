# Landing note: full-check-script

**Why.** After the harness migration, the Full check ran only the Unity tests and the meta check, a subset of the 1.x gate. A change to `NativeBridge~/`, `Runtime/**.cs` or `Samples~/` could land with its native build, its desktop harness or its Samples~ compile never run. The item also feared that a build's check tested the main checkout instead of the build's tree.

**What changed.**
- `Planning~/host-run/full_check.py` is new (stdlib only). It reads `git diff --name-only <base>...HEAD` first (`--base`, default `main`), then runs `host_run.py EditMode PlayMode` and passes a non-zero exit straight through. Next it fails on a `Tests` or `Tests.meta` leftover, or on a tracked change not in `HEAD`, so a green always proves the commit. When the diff calls for them, it then runs the arm64 build and desktop harness (on `NativeBridge~/` or a confgen-linked source) and the Samples~ compile (on `Runtime/**.cs` or `Samples~/`). It exits 3 if any gate stops, 1 if any is red, else 0. The diff is read with `--no-renames`, so a file moved out of a trigger area still triggers its gate. A changed `expectations.json` is a stop, because a re-pin is on the hold-list.
- The `CLAUDE.md` Full check line now calls `full_check.py --base main`, then meta_check. The Fast check is unchanged.
- `Planning~/verification-recipe.md` gets one dated note naming the script.

**Scope.** Gap 2 needed no code. `host_run.py` already points the host's `file:` at the tree it runs from, and it is not green on any other `resolved:` value. The run below proves it.

**Trade-offs.**
- The harness's exit 1 maps to 3 only because the desktop chain runs as two `bash -c` calls, the build prefix and then the harness alone. A build failure is red, never a stop.
- The Samples~ csproj is read from the recipe's listing on each run, so the script holds no second copy.
- The arm64 block runs under `bash -e`, and the old `.so` is deleted first, so "built" means this run built it.
- Binding 3's mutation check stays manual. The gate checks `Build succeeded` and `0 Error(s)` only.
- No subprocess timeouts. A gate that triggers the native build can push the whole call past Claude Code's 10-minute foreground Bash limit.

**What it could break.** A build in a fresh tree that touches `NativeBridge~/` now goes red until that tree's `NativeBridge~/vendor/` is provisioned. The red line names the README section that does it.

**How it was proven.**
- The full check on `f9ccd12` came back green with exit 0. EditMode was 239/239/0/0 and PlayMode 792/792/0/0. `resolved: file:D:/Workspace/VoXR-Speech-Recognition/.claude/worktrees/full-check-script` printed on both, and the host was at rest. Native and samples skipped, and meta-check passed.
- On the diff from `94d84a1^`, all four gates ran on the real toolchain. The arm64 `.so` was built, the harness matched 52/52 transcripts, and the samples build succeeded with 0 errors.
- Unit runs with stub commands covered the trigger table, leftover detection, the harness exit mapping (1 is a stop, 2 is red, 51/52 is red), the exit folding, and that the constants match the recipe verbatim. A canary also showed the samples gate going red.
- A first independent verdict rejected on a false green: a rename hid the old path from the triggers. It was fixed, and a fresh independent verdict accepted the change with non-blocking points only. Three of those were taken (trail).

**Look-list.** None beyond the trail. Nothing here touches device behavior, so no Human check applies.

## Follow-ups
- A gate run that triggers the native build can exceed the 10-minute foreground Bash limit, so split the call or add a resumable mode if a build hits it.
- The samples gate could count the 7 compiled sample files (the recipe's cheap check) to rule out a green that compiled nothing.
- Fixture changes under `Tests~/Fixtures/audio/tts/` trigger no harness run. The item's trigger text leaves them out.
