# r5-take-overflow landing note

**Why.** The R5 recorder hung on an overflowed take. Once the bridge's tap overflows it takes no more samples until it is armed again, so the take never reached the end of its tail. The recorder read the overflow flags only when a take completed or the app left. The operator was left with a take stuck in Speaking or Tail until a doff or the system menu cut it.

**What changed.**
- `RecorderSession.EndAtOverflow` (Core) ends a running take whose tap-overflow flag is set. The take stops at the samples it captured and goes to review, where the panel already says it is invalid. Keep or Redo writes it with its flag, and the prompt comes back. A take with under 2 samples writes nothing, as with a cut.
- Each take now holds its cut point. `Interrupt` and `EndAtOverflow` set it, and `Write` reads it, so an overflowed take's record clamps `cue` and `done` the same way a cut does and keeps `0 < cue < done <= samples`. Its `cut` key is the overflow point.
- `R5RecorderApp` checks the tap's flag after each drain during a take and ends the capture when it is set. During enrollment, unless the user is away, it re-arms an overflowed tap, which would otherwise starve the liveness check the same way.
- `Tests~/Fixtures/R5-STORE.md` (the `cut` row) and the recorder README's warning step say a tap overflow cuts a take.

**Scope.** Only the recorder under `Planning~/features/r5-recorder-scene/recorder/` and the store doc. No package runtime, no assembler, no native bridge change.

**Trade-offs.** An overflowed take goes through review instead of being written at once as `redo` / `interrupted`. That keeps the review's warning the README already promises. The cost is one Keep or Redo press on a take that is invalid either way. Its record can have status `ok` with `tapOverflow` true and a `cut`, and the assembler never chooses it.

**What it could break.** A take whose last drain after the disarm completes it goes to review as before, with no cut. A leave during an overflowed take still cuts it as `redo` / `interrupted`. The normal take and the leave paths call the same code as before.

**How it was proven.**
- `bash Planning~/features/r5-recorder-scene/prove.sh` gives PASS for A1, A3 to A9, A11 and A12. A1 compiles the app. The driver's retake case passes two new checks. An overflow while speaking ends the take in review with its flag, Keep logs it with cut = samples = done, and the prompt comes back. An overflow with under 2 samples writes nothing. The case store holding that take assembles with exit 0. A2 fails as it does on main. It is r5-recorder-scene's own diff-scope rule, and it expects exactly `Runtime/AssemblyInfo.cs` changed outside the `~` folders, which this branch does not touch.
- An independent reviewer, briefed from the item and the diff, passed it with no blocking finding. It traced each stage, the race where the last drain completes the take, and record validity. Two of its notes are in. The store doc now says a take the tap overflowed in its tail runs to its end with `cut` null. The enrollment re-arm no longer fires while the user is away. Its third note is the look-list item below: the app's wiring has compile proof only, because the tap reads no overflow off device.
- The full check runs on the pull request's head, the commit that carries the trail's report row.

**Look-list.** On the headset: a real tap overflow needs the app to stall about 5.5 s mid-take. It was not forced on device, so the app's overflow wiring is proven by compilation and review only.

## Follow-ups

- None.
