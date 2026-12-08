---
slug: r17-partial-words-follow-up-2
kind: deferral
route: untriaged
status: taken r17-pw-error-key
checked: 2026-12-04
raised: 2026-12-04; r17-partial-words landing note
title: `VoxrSpeechRecogniser.DispatchJsonResult` (`Runtime/VoxrSpeechRecogniser.cs:653`) treats any JSON containing the string
---

`VoxrSpeechRecogniser.DispatchJsonResult` (`Runtime/VoxrSpeechRecogniser.cs:653`) treats any JSON containing the string `"error"` as an error, so a result whose words include the word "error" is misread. This happens for finals today, and for every words-on partial once r17-runtime turns the switch on.

From Planning~/features/r17-partial-words/landing.md of r17-partial-words.
