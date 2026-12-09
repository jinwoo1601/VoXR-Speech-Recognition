# BLOCKED: sound-alike-matching

## Why this is blocked

The work is proven and ready to land, but ruling R4 holds the landing until there is a design for the cross-command shapes. Your ruling at 2026-12-09T10:52Z was "Needs a design first". The build does not open a design, because G0 belongs to you. Nothing else blocks it.

## State at ec4fd3b

The branch `worktree-sound-alike-matching` is pushed. The landing note is `Planning~/features/sound-alike-matching/landing.md`.

- **Full check:** green. EditMode is 252/252/0/0 and PlayMode is 912/912/0/0. The tests-leftovers check is clean, and the samples compile gate and meta_check pass.
- **A1 to A21:** every criterion is proven by its named proof. A2 is read as ruling R3 reads it.
- **Review:** an independent review, with re-reviews of each blocking fix. The last verdict, on d2210c3, is ACCEPT. The changes since are two documentation lines and one comment, all from that review's notes.

## Rulings and how they were applied

- **R1:** one `LogAssert.Expect` for the live-pair line (d2210c3).
- **R2:** `schemaVersion` 5, and the test is now `SchemaVersion_IsFive` (d2210c3).
- **R3:** guard (a) stands, and "close two fire" stays unfired.
- **The host lock:** cleared after the Testground main session said it was safe.

## What R4 holds

These shapes cross from one command to the next. Within a single pattern, switching the feature on never scores lower than switching it off. Across commands in one utterance, these shapes still change the outcome:

- With `set heading {h}` exactly 3 words wide and a separate `to base now` command, "set heading one two to base now" reads h = "one two two", and `to base now` stops firing.
- An optional literal that ends its pattern takes the next command's first word. For example, "go two ahead now" fires `go now ?to`.
- A command said twice, or an earlier fragment matched through a pair, wins on its earlier start. This happened on 28 of 120,000 fuzz rows, and none of them stops a command that fires with the switch off.

`KNOWN_LIMITATIONS.md` documents all of them.

## To go on

Choose one:

- **Name the cross-command design work at G0.** Once it is locked, the build can land with that design's outcome, or land now with these shapes documented and the design as follow-up work.
- **Rule that this landing need not wait.** The build then opens the pull request from ec4fd3b, re-runs the full check on its head, and reports FINISHED.
