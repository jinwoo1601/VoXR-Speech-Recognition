---
id: adr-0009
title: The wrong-fire kill reads on the gated rerun, every group deciding, over moderate-noise groups only
status: accepted
date: 2026-12-04
topic: r17-eager-commit
---

# adr-0009 — The wrong-fire kill reads on the gated rerun, every group deciding, over moderate-noise groups only

## The fork

The human's G0 ruling (2026-12-04, "Agreed") set R17's kill as the wrong-fire rate against the truth, killed above ~1 %, with rescues reported beside it.

It left open which bench groups that rate is read on, and whether it is read before or after the confidence gate.

The probe found 0 wrong fires on clean audio and 1/10 at s0.9-snr5, where the partial "disengage" committed cease_fire().

Its groups never pool, and each holds 7 to 36 clips with a would-be fire, so one wrong fire in any group reads far above 1 % (findings, Resolution).

The probe ran ungated, because partials carried text only (findings, header).

vosk 0.3.45's partial words carry real MBR confidences (recon §2), so a gated rerun is possible.

The human's G0 ruling also named adding the gate as part of the first step.

## Options considered

1. **(A) Every group, gated.** On the gated rerun, every group decides: clean, each grid condition, each voice, paced. A gated wrong-fire rate above ~1 % in any one kills R17. It is strictest against phantom commands. On TTS it means zero wrong fires everywhere.
2. **(B) Moderate noise, gated.** Clean, the voices, paced and every condition at SNR 10 or above decide. The SNR-5 groups are reported and listed in KNOWN_LIMITATIONS but cannot kill. It keeps R17 alive in heavy noise, at the cost of phantom fires there.
3. **(C) The ungated re-score decides now.** The existing logs already read 1/10 at s0.9-snr5, so R17 would be dead before the gate it would ship with was ever measured. This was not put to the human as an option. It is recorded because the human's G0 ruling makes the gate part of the first step.

## The decision

**Option (A): every group, gated.**

Only the gated rate counts toward the kill.

The phase 1 re-score is reported beside it and never kills.

## Why the rejected options lost

- **(B) Moderate noise, gated** — it accepts phantom commands exactly where the final path also struggles, against ruling 8's line that users detect about 2 % of insertions and that a retraction nobody notices is a phantom with extra steps (05-rulings, ruling 8). It would win if a runtime noise estimate could switch the feature off in heavy noise, which nothing provides today.
- **(C) The ungated re-score decides now** — it judges a feature that would never ship ungated. It would win if partials could not carry confidences, which recon §2 rules out for 0.3.45.

## Consequences

- On TTS, R17 survives only with zero gated wrong fires in every group, so it can die on one clip. That is accepted.
- R17 lives only if the gate, with the hold, removes the 'disengage' fire.
- A surviving R17 is still not proven (adr-0008): default-on waits for R5.
- The verdict and T are the human's after phase 2.
- Phase 2 needs the bridge change (partial words), which is on the hold-list, so its Quest check is the human's.

## Status

Accepted on 2026-12-04 by the human's ruling in session, quoted: "Every group, gated (Recommended)". The ruling took the recommended option.
