---
slug: r17-partial-words-follow-up-1
kind: deferral
route: untriaged
status: taken r17-pw-null-recognizer
checked: 2026-12-09
raised: 2026-12-04; r17-partial-words landing note; widened 2026-12-09 by r17-pw-issues explore
title: A failed SetGrammar leaves the bridge and EditorMicBackend with a null recognizer; later calls crash in libvosk
---

`vosk_bridge_set_grammar` (`NativeBridge~/src/vosk_bridge.cpp:470`) frees `g_recognizer` before building the new one; when `vosk_recognizer_new_grm` / `vosk_recognizer_new` returns NULL (:492) the bridge stays initialised with `g_recognizer == nullptr`. Entry points gate only on `g_initialised` / `g_running`, so `vosk_bridge_set_partial_words` (`configure_recognizer`, :159), `vosk_bridge_reset` (:431) and `vosk_bridge_start` / `start_push` (recognition loop, :222, :258) pass NULL to libvosk and crash. (`vosk_bridge_set_partial_timing` only sets a flag; its crash comes later, from start.)

`EditorMicBackend.SetGrammar` (`Runtime/EditorMicBackend.cs:331-349`) has the same hole: it frees first and leaves `_recognizer == IntPtr.Zero` while `IsInitialised` stays true, so `Start` (:256), `Reset` (:292), `StartPlayback` (:554) and the tick (:458) pass `IntPtr.Zero` to libvosk and crash the Editor.

Fix ruled by the human (r17-pw-issues, 2026-12-09, "Go straight to build"): in both `vosk_bridge_set_grammar` and `EditorMicBackend.SetGrammar`, build the new recognizer first and swap it in only on success, so a failure keeps the old recognizer and grammar; plus null guards on the bridge's `set_partial_words`, `reset` and `start`.

Native-bridge change: `libvosk-bridge.so` rebuild and the on-device Quest check (hold-list). Evidence: `Planning~/features/r17-pw-issues/explore.md` on branch `worktree-r17-pw-issues`, head 4b88105.

From Planning~/features/r17-partial-words/landing.md of r17-partial-words.
