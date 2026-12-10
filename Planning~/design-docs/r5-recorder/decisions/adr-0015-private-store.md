---
id: adr-0015
title: A private store outside the public repo over committing the audio, or the pilot alone, to Tests~
status: accepted
date: 2026-12-10
topic: r5-recorder
---

# A private store outside the public repo over committing the audio, or the pilot alone, to Tests~

## The fork

Where the recordings and their manifest live. R6 first imagined the corpus committed under `Tests~/Fixtures/audio/human` (`Planning~/research/2026-09-05-next-level/research/R6-evaluation-methodology.md`, Tier 1, 1a: `human-dev` "committed and freely used"), which holds only `.gitkeep` today. The package repo is public (`gh repo view`: visibility PUBLIC), the host consumes the package by path, and consumers install it by git URL, so anything committed there is published with every voice in it and downloaded by every consumer. The recorder, the assembler and the manifest all need a home before the build starts.

## Options considered

- **(A) A private store.** The audio and its manifest live outside the public package repo, such as in a private git repo or a local folder, with the rig pointed at its path. The public repo holds only the recorder, the assembler and the manifest schema. It buys consent that covers only private use and no weight on consumers. It costs reproducibility from the public repo.
- **(B) Commit under `Tests~/Fixtures/audio/human` in the public repo**, as R6 first imagined. It buys a corpus anyone can reproduce from the repo. At campaign scale that is 900 takes, about 260 MB of 48 kHz audio (provisional estimate), downloaded by every git-URL consumer, and each speaker's consent must cover public release of their voice.
- **(C) The pilot public, the campaign private.** The pilot, about 9 MB (provisional estimate), is committed; the campaign goes to a private store. It buys a reproducible pilot. It needs public-release consent from both pilot speakers.

## The decision

(A), a private store. The audio and the corpus manifest live outside the public package repo, and the rig is pointed at the store's path. The public repo holds the recorder, the assembler and the manifest schema, and `Tests~/Fixtures/audio/human` stays empty.

## Why the rejected options lost

- **(B) Commit to `Tests~`.** It publishes every speaker's voice, which every speaker's consent would have to cover, and it puts about 260 MB (provisional estimate) into every git-URL consumer's download. It would win if every speaker consented to public release and the package moved to a registry that strips `Tests~`.
- **(C) The pilot public.** It needs public-release consent from both pilot speakers, and it keeps two homes and two consent forms for one corpus. It would win if both pilot speakers consented to public release and a pilot anyone could replay from the public repo were worth that second home.

## Consequences

- Consent covers only private use.
- The corpus cannot be reproduced from the public repo, and CI never sees it. The rig is on-demand anyway (`Planning~/design-docs/joined-rig/decisions/adr-0004-on-demand-instrument.md`).
- The store's medium and path are open; the owner is the human.
- `Tests~/Fixtures/audio/human` stays empty.

## Status

Accepted on 2026-12-10 by the human's words, quoted: "Private store (Recommended)".
