---
slug: r17-partial-words-follow-up-1
kind: deferral
route: untriaged
status: taken r17-pw-issues
checked: 2026-12-04
raised: 2026-12-04; r17-partial-words landing note
title: `vosk_bridge_set_partial_words` and `vosk_bridge_set_partial_timing` (`NativeBridge~/src/vosk_bridge.cpp:512`) pass a nu
---

`vosk_bridge_set_partial_words` and `vosk_bridge_set_partial_timing` (`NativeBridge~/src/vosk_bridge.cpp:512`) pass a null `g_recognizer` to libvosk, and crash, when called after a failed `vosk_bridge_set_grammar` has left the bridge initialised without a recognizer.

From Planning~/features/r17-partial-words/landing.md of r17-partial-words.
