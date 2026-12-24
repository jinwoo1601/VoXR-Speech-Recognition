---
slug: doubled-digits
kind: feature
route: light-lane
status: taken we6pd8cj
checked: 2026-12-24
raised: 2026-12-24; the human in the main session, "open doubled-digits at build with this patch", after The Long Burn's repeated-eight session asked for it
title: A repeated digit in a NumberSequence slot is dropped: add the ten doubled digits to the grammar as phrases
---

The fault: with a NumberSequence slot, `CollectGrammarEntries` (`Runtime/Commands/VoxrCommandParser.cs`, line 3787 on main c9b52b4) adds each digit only as a lone word. VOSK estimates a bigram model from the grammar entries, so a digit followed by the same digit has no seen transition and backs off: "intercept track one two eight eight" decodes as "one two eight", "one two eight it" or "one eighty three". The human saw it on a Quest in The Long Burn.

The change: the patch below. It adds the phrases "zero zero" to "nine nine" whenever a NumberSequence slot exists, and two parser tests. `git apply --check` passed on c9b52b4; no test of ours has been run on it.

Evidence, from The Long Burn's repeated-eight build, not reproduced here: a probe with VoXR's x86_64 libvosk.dll and vosk-model-small-en-us-0.15 on Windows TTS audio (2 voices x 4 rates, 8 runs a track). It is synthetic speech, not a human voice.

| Track | Grammar today | Plus the ten doubled digits | Plus all 100 digit pairs |
|---|---|---|---|
| 1288 | 2/8 | 8/8 | 7/8 |
| 1188 | 5/8 | 8/8 | 7/8 |
| 1255 | 6/8 | 8/8 | 8/8 |
| 1883 | 2/8 | 7/8 | 7/8 |
| 1201, 1301, 1233, 1244, 1400 | 8/8 each | 8/8 each | 8/8 each |

Its files: `D:/Workspace/VR FTL-Like 3.trees/repeated-eight-we6oji03/docs/features/repeated-eight/` (blocked.md, probe/, voxr-doubled-digits.patch). Read only; that tree belongs to another project.

Done means:
- The grammar holds the ten doubled-digit phrases with a NumberSequence slot and none of them without one; the patch's two tests pass.
- The sound-alike table, which reads `CollectGrammarEntries` too (line 730), has the same live set with and without the change. Expected, since every word of a doubled phrase is already a lone entry; unverified.
- `Documentation~/command-sets.md` line 16, which lists what the grammar always contains, and the changelog's `[Unreleased]` say so.
- The project's full check is green.

Bound: `NativeBridge~/harness/expectations.json` pins its own copy of a grammar that includes digit words. Whether it must follow this change is for the build to find out. A re-pin is on the hold-list: do not re-pin; stop at ready with the evidence and wait for the human's verdict.

After the merge: The Long Burn's repeated-eight build needs the commit on main that holds the change, to bump its pin from a95e298c. The main session sends it.

The patch, against main c9b52b4:

```diff
diff --git a/Runtime/Commands/VoxrCommandParser.cs b/Runtime/Commands/VoxrCommandParser.cs
index 453c5a5..7d7e250 100644
--- a/Runtime/Commands/VoxrCommandParser.cs
+++ b/Runtime/Commands/VoxrCommandParser.cs
@@ -3791,6 +3791,7 @@ namespace VoXR.Commands
                 {
                     foreach (string word in VoxrNumberParser.DigitVocabulary)
                         uniqueWords.Add(word);
+                    uniqueWords.UnionWith(DoubledDigitPhrases);
                     break;
                 }
             }
@@ -3810,6 +3811,16 @@ namespace VoXR.Commands
             return uniqueWords;
         }
 
+        // VOSK builds a bigram model from the grammar, so a digit said twice has no seen
+        // transition and backs off: "one two eight eight" decoded as "one two eight",
+        // "one two eight it" or "one eighty three". A phrase per doubled digit gives that
+        // transition a count. All hundred digit pairs measured worse than these ten.
+        static readonly string[] DoubledDigitPhrases =
+        {
+            "zero zero", "one one", "two two", "three three", "four four",
+            "five five", "six six", "seven seven", "eight eight", "nine nine",
+        };
+
         // Adds a word sequence as one phrase entry, plus every word individually.
         // The single words are kept deliberately: an utterance the VAD splits
         // mid-phrase still has to decode as fragments, and a phrase-only grammar
diff --git a/Tests~/Runtime/VoxrCommandParserTests.cs b/Tests~/Runtime/VoxrCommandParserTests.cs
index 3cd3268..0c44aaf 100644
--- a/Tests~/Runtime/VoxrCommandParserTests.cs
+++ b/Tests~/Runtime/VoxrCommandParserTests.cs
@@ -1014,6 +1014,24 @@ namespace VoXR.Tests.Runtime
             Assert.IsTrue(json.Contains("\"hundred\""), "Should contain 'hundred'");
         }
 
+        [Test]
+        public void GrammarJson_ContainsDoubledDigitPhrases_WhenNumberSequenceExists()
+        {
+            string json = CreateNumericParser().GenerateGrammarJson();
+
+            foreach (string digit in new[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" })
+                Assert.IsTrue(json.Contains($"\"{digit} {digit}\""), $"'{digit} {digit}' should be a phrase");
+            Assert.IsFalse(json.Contains("\"one two\""), "only doubled digits are phrases");
+        }
+
+        [Test]
+        public void GrammarJson_NoDoubledDigitPhrases_WhenNoNumberSequence()
+        {
+            string json = CreateParser().GenerateGrammarJson();
+
+            Assert.IsFalse(json.Contains("\"eight eight\""), "'eight eight' needs a NumberSequence slot");
+        }
+
         [Test]
         public void GrammarJson_NoDigitVocab_WhenNoNumberSequence()
         {
```
