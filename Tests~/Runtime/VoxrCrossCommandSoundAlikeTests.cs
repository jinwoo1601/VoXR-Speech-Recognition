// ============================================================================
// Purpose:  Tests for the cross-command sound-alike fallback (cross-command-sound-alike requirements A1-A7, A10, A11)
// Layer:    Tests.Runtime
// Owns:     VoxrCrossCommandSoundAlikeTests, VoxrCrossCommandSoundAlikeRecogniserTests (public classes)
// Depends:  VoxrCommandParser, VoxrCommandRecogniser, VoxrSoundAlikeOptions
// ============================================================================
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VoXR.Commands;

namespace VoXR.Tests.Runtime
{
    // Parser-level behaviour. Each test name carries the criterion it proves.
    public class VoxrCrossCommandSoundAlikeTests
    {
        const float FireGate = 0.6f;

        static VoxrCommandDefinition Cmd(string intent, params string[][] patterns) =>
            new VoxrCommandDefinition(intent, patterns);

        static string[] P(params string[] elements) => elements;

        static string[] Tok(string text) => text.Split(' ');

        static VoxrCommandParser Build(
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            bool on = true
        ) => new VoxrCommandParser(slots, commands, soundAlikes: on ? null : VoxrSoundAlikeOptions.Off);

        // Distinct per word, so equal confidences mean equal spans.
        static VoxrWord[] Words(string text)
        {
            var tokens = Tok(text);
            var words = new VoxrWord[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
                words[i] = new VoxrWord(tokens[i], 0.95f - 0.03f * i, i * 0.3f, (i + 1) * 0.3f);
            return words;
        }

        static VoxrSlotDefinition[] Shape1Slots(int headingMinWords) =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("heading", minWords: headingMinWords, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4),
            };

        static VoxrCommandDefinition[] Shape1Commands() =>
            new[] { Cmd("set_heading", P("set", "heading", "{heading}")), Cmd("to_base_now", P("to", "base", "now")) };

        // Shape 1's grammar beside issue #219's `range to track {track}`.
        static VoxrCommandDefinition[] MixedCommands() =>
            new[]
            {
                Cmd("set_heading", P("set", "heading", "{heading}")),
                Cmd("to_base_now", P("to", "base", "now")),
                Cmd("query_closure", P("range", "to", "track", "{track}")),
            };

        static VoxrCommand? Result(VoxrCommandResult[] results, string intent)
        {
            foreach (var result in results)
            {
                if (result.Command.Intent == intent)
                    return result.Command;
            }
            return null;
        }

        static bool Fires(VoxrCommandResult[] results, string intent, VoxrCommandDefinition[] commands)
        {
            var cmd = Result(results, intent);
            return cmd.HasValue
                && cmd.Value.Score >= FireGate
                && !VoxrCommandParser.HasUnfilledRequiredSlot(
                    cmd.Value,
                    Array.Find(commands, c => c.Intent == intent)
                );
        }

        static string SlotText(VoxrCommand cmd) =>
            string.Join(",", Array.ConvertAll(cmd.Slots, slot => slot.ToString()));

        // A6: the parse keeps a whole extraction, and on a fallback it is the switch-off parse.
        static VoxrCommandResult[] ParsesAsSwitchedOff(
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            string heard
        )
        {
            var on = Build(slots, commands);
            var off = Build(slots, commands, on: false);

            var actual = on.Parse(heard, Words(heard));
            var expected = off.Parse(heard, Words(heard));

            Assert.IsNotNull(on.LastSoundAlikeFallback, $"\"{heard}\" keeps the exact extraction");
            Assert.AreEqual(expected.Length, actual.Length, "as many commands as switched off");
            for (int i = 0; i < expected.Length; i++)
            {
                var e = expected[i].Command;
                var a = actual[i].Command;
                Assert.AreEqual(e.Intent, a.Intent, $"command {i} in switch-off order");
                Assert.AreEqual(e.MatchedPatternIndex, a.MatchedPatternIndex);
                Assert.AreEqual(e.Score, a.Score, 0f, $"command {i}'s score");
                Assert.AreEqual(e.Confidence, a.Confidence, 0f, $"command {i}'s confidence");
                Assert.AreEqual(SlotText(e), SlotText(a), $"command {i}'s slot values");
            }
#if UNITY_EDITOR
            Assert.AreEqual(actual.Length, on.LastParseDiagnostics.Length);
            foreach (var entry in on.LastParseDiagnostics)
                CollectionAssert.IsEmpty(entry.Substitutions, "the exact extraction takes no pair");
#endif
            return actual;
        }

        // ---------- A1: shape 1 ----------

        [Test]
        public void A1_Shape1_HeadingExactlyThreeWide_ToBaseNowFiresAsSwitchedOff()
        {
            var commands = Shape1Commands();

            var results = ParsesAsSwitchedOff(Shape1Slots(3), commands, "set heading one two to base now");

            Assert.IsTrue(Fires(results, "to_base_now", commands), "to base now fires");
            Assert.AreEqual(0.6f, Result(results, "to_base_now").Value.Score, 1e-6f);
            Assert.IsFalse(Fires(results, "set_heading", commands), "set heading does not fire");
        }

        [Test]
        public void A1_Shape1_HeadingOneToThreeWide_BothFire()
        {
            var commands = Shape1Commands();
            var parser = Build(Shape1Slots(1), commands);

            var results = parser.Parse("set heading one two to base now");

            Assert.IsTrue(Fires(results, "set_heading", commands));
            Assert.AreEqual("one two", Result(results, "set_heading").Value.GetSlot("heading"));
            Assert.IsTrue(Fires(results, "to_base_now", commands));
            Assert.IsNull(parser.LastSoundAlikeFallback, "counts are equal, nothing changes");
        }

        // ---------- A2: shape 2 ----------

        [Test]
        public void A2_Shape2_AnOptionalLiteralEndingItsPattern_TwoAheadNowFiresAsSwitchedOff()
        {
            var commands = new[] { Cmd("go_now", P("go", "now", "?to")), Cmd("two_ahead_now", P("two", "ahead", "now")) };

            var results = ParsesAsSwitchedOff(Array.Empty<VoxrSlotDefinition>(), commands, "go two ahead now");

            Assert.IsTrue(Fires(results, "two_ahead_now", commands));
            Assert.AreEqual(1f, Result(results, "two_ahead_now").Value.Score);
            Assert.IsFalse(Fires(results, "go_now", commands), "go now does not fire");
        }

        [Test]
        public void A2_Shape2_WaitForBesideFourStop_BothStillFire()
        {
            var commands = new[] { Cmd("wait", P("wait", "?for")), Cmd("four_stop", P("four", "stop")) };
            var on = Build(Array.Empty<VoxrSlotDefinition>(), commands);
            var off = Build(Array.Empty<VoxrSlotDefinition>(), commands, on: false);

            var results = on.Parse("wait four stop");

            Assert.IsTrue(Fires(results, "wait", commands));
            Assert.IsTrue(Fires(results, "four_stop", commands));
            var switchedOff = off.Parse("wait four stop");
            Assert.AreEqual(switchedOff.Length, results.Length);
            for (int i = 0; i < results.Length; i++)
                Assert.AreEqual(switchedOff[i].Command.Intent, results[i].Command.Intent);
        }

        // ---------- A3: said twice ----------

        static VoxrSlotDefinition[] SaidTwiceSlots() =>
            new[] { VoxrSlotDefinition.NumberSequence("b", minWords: 1, maxWords: 2) };

        static VoxrCommandDefinition[] SaidTwiceCommands() =>
            new[] { Cmd("set", P("set", "{b}")), Cmd("mode_weapons", P("switch", "to", "weapons")) };

        [Test]
        public void A3_SaidTwice_ParsesToSetOnceWithTheRepeatsValue()
        {
            var results = ParsesAsSwitchedOff(SaidTwiceSlots(), SaidTwiceCommands(), "set to three set three");

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual("set", results[0].Command.Intent);
            Assert.AreEqual("three", results[0].Command.GetSlot("b"));
        }

        // ---------- A4: rescues stand ----------

        [TestCase("range to track one to four four", "one two four four")]
        [TestCase("range to track one to zero one", "one two zero one")]
        public void A4_Issue219_StillFiresTheRescuedTrack(string heard, string track)
        {
            var commands = MixedCommands();
            var parser = Build(Shape1Slots(3), commands);

            var results = parser.Parse(heard);

            Assert.IsTrue(Fires(results, "query_closure", commands));
            Assert.AreEqual(track, Result(results, "query_closure").Value.GetSlot("track"));
            Assert.IsNull(parser.LastSoundAlikeFallback);
        }

        [Test]
        public void A4_AFragmentTheExactExtractionReturnsBelowTheGate_DoesNotRevertTheRescue()
        {
            // Read exactly, "full" begins a `full stop` that scores below minScore and fires in
            // neither extraction.
            var commands = new[]
            {
                Cmd("query_closure", P("range", "to", "track", "{track}")),
                Cmd("full_stop", P("full", "stop")),
            };
            var slots = new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) };
            var options = new VoxrSoundAlikeOptions(true, new[] { new VoxrSoundAlikePair("four", "full") }, null);
            var parser = new VoxrCommandParser(slots, commands, soundAlikes: options);
            var switchedOff = Build(slots, commands, on: false).Parse("range to track one full zero four");

            var results = parser.Parse("range to track one full zero four");

            Assert.IsNotNull(Result(switchedOff, "full_stop"), "the exact extraction returns the fragment");
            Assert.IsFalse(Fires(switchedOff, "full_stop", commands));
            Assert.IsNull(parser.LastSoundAlikeFallback);
            Assert.IsTrue(Fires(results, "query_closure", commands));
            Assert.AreEqual("one four zero four", Result(results, "query_closure").Value.GetSlot("track"));
        }

        [Test]
        public void A4_AFragmentOfAnotherIntentAheadOfALaterCommand_KeepsTheExtractionThroughPairs()
        {
            // Read exactly, "dial to three" is no dial, so dial is an intent only the extraction
            // through pairs returns: free.
            var slots = new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 2) };
            var commands = new[] { Cmd("dial", P("dial", "{n}")), Cmd("mode_weapons", P("switch", "to", "weapons")) };
            var parser = Build(slots, commands);

            var results = parser.Parse("dial to three switch to weapons");

            Assert.IsNull(parser.LastSoundAlikeFallback);
            Assert.AreEqual(2, results.Length);
            Assert.AreEqual("dial", results[0].Command.Intent);
            Assert.AreEqual("two three", results[0].Command.GetSlot("n"));
            Assert.IsTrue(Fires(results, "mode_weapons", commands));
        }

        [Test]
        public void A4_EqualCountsWithDifferentValues_KeepTheValuesThroughPairs()
        {
            var slots = new[] { VoxrSlotDefinition.NumberSequence("heading", minWords: 1, maxWords: 3) };
            var commands = new[]
            {
                Cmd("set_heading", P("set", "heading", "{heading}")),
                Cmd("mode_weapons", P("switch", "to", "weapons")),
            };
            var parser = Build(slots, commands);
            var switchedOff = Build(slots, commands, on: false).Parse("set heading one to five");

            var results = parser.Parse("set heading one to five");

            Assert.IsTrue(Fires(switchedOff, "set_heading", commands), "the exact extraction returns it at the gate");
            Assert.AreEqual(1, switchedOff.Length);
            Assert.AreEqual("one", switchedOff[0].Command.GetSlot("heading"), "read exactly");
            Assert.IsNull(parser.LastSoundAlikeFallback);
            Assert.IsTrue(Fires(results, "set_heading", commands));
            Assert.AreEqual(1, results.Length);
            Assert.AreEqual("one two five", results[0].Command.GetSlot("heading"));
        }

        // ---------- A5: a mixed utterance falls back whole ----------

        [Test]
        public void A5_ARescueBesideShape1_FallsBackWhole()
        {
            var commands = MixedCommands();

            var results = ParsesAsSwitchedOff(
                Shape1Slots(3),
                commands,
                "range to track one to four four set heading one two to base now"
            );

            Assert.IsFalse(Fires(results, "query_closure", commands), "the range rescue is silent");
            Assert.IsTrue(Fires(results, "to_base_now", commands), "to base now fires");
        }

        // ---------- A7: within-pattern shapes untouched ----------

        [Test]
        public void A7_ASoundAlikeAtTheStartOfARun_StillReadsAsItsDigit()
        {
            var commands = Shape1Commands();
            var parser = Build(Shape1Slots(1), commands);

            var results = parser.Parse("set heading to five");

            Assert.IsTrue(Fires(results, "set_heading", commands));
            Assert.AreEqual("two five", Result(results, "set_heading").Value.GetSlot("heading"));
        }

        [Test]
        public void A7_ARequiredHomophoneLiteralBeforeASlot_TakesTheWord()
        {
            var slots = new[] { VoxrSlotDefinition.NumberSequence("range", minWords: 1, maxWords: 2) };
            var parser = Build(slots, new[] { Cmd("close_to", P("close", "to", "{range}", "clicks")) });

            var results = parser.Parse("close two three clicks");

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1f, results[0].Command.Score);
            Assert.AreEqual("three", results[0].Command.GetSlot("range"));
        }

        // ---------- A10: the eager gate ----------

        static EagerCommitVerdict Verdict(VoxrCommandParser parser, string buffer) =>
            parser.TryEagerCommit(Tok(buffer), null, FireGate, 0.4f);

        [Test]
        public void A10_Shape1_ABufferWhosePairTakenWordCanStartAPattern_DoesNotCommit()
        {
            var parser = Build(Shape1Slots(3), Shape1Commands());

            Assert.AreNotEqual(EagerCommitVerdict.Commit, Verdict(parser, "set heading one two to"));
            Assert.AreEqual(
                EagerCommitVerdict.Commit,
                Verdict(parser, "set heading one two two"),
                "the same command with no pair taken commits"
            );
        }

        [Test]
        public void A10_ABufferThatFallsBackAsItStands_GetsTheSwitchOffVerdict()
        {
            // Through the pair `set {b}` spans "set one to" and would commit; exactly, set has
            // no b and `one to` is the command, which does not start the buffer.
            var slots = new[] { VoxrSlotDefinition.NumberSequence("b", minWords: 2, maxWords: 2) };
            var commands = new[] { Cmd("set", P("set", "{b}")), Cmd("one_to", P("one", "to")) };
            var on = Build(slots, commands);
            var off = Build(slots, commands, on: false);

            Assert.AreEqual("one_to", on.Parse("set one to")[0].Command.Intent, "the flush falls back");
            Assert.IsNotNull(on.LastSoundAlikeFallback);
            Assert.AreEqual(Verdict(off, "set one to"), Verdict(on, "set one to"));
            Assert.AreEqual(EagerCommitVerdict.None, Verdict(on, "set one to"));
            Assert.AreEqual(
                EagerCommitVerdict.Commit,
                Verdict(on, "set one two"),
                "a buffer that does not fall back commits"
            );
        }

        // ---------- A11: the hold covers a pattern a slot leads ----------

        static VoxrSlotDefinition[] SquadSlots() =>
            new[] { new VoxrSlotDefinition("squad", new[] { "two alpha", "bravo" }) };

        static VoxrCommandDefinition[] SquadCommands() =>
            new[] { Cmd("go_to", P("go", "to")), Cmd("squad_move", P("{squad}", "move")) };

        [Test]
        public void A11_APairTakenWordThatBeginsAMultiWordSlotValue_DoesNotCommit()
        {
            var commands = SquadCommands();
            var parser = Build(SquadSlots(), commands);

            Assert.AreNotEqual(EagerCommitVerdict.Commit, Verdict(parser, "go two"));
            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(parser, "go to"), "with no pair taken it commits");
            var whole = parser.Parse("go two alpha move");
            Assert.IsTrue(Fires(whole, "squad_move", commands), "the next words complete squad move");
            Assert.AreEqual("two alpha", Result(whole, "squad_move").Value.GetSlot("squad"));
        }

        [Test]
        public void A11_APairTakenDigitBeforeANumberSlotTwoWide_DoesNotCommit()
        {
            var slots = new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 2, maxWords: 2) };
            var commands = new[] { Cmd("go_to", P("go", "to")), Cmd("n_ahead", P("{n}", "ahead")) };
            var parser = Build(slots, commands);

            Assert.AreNotEqual(EagerCommitVerdict.Commit, Verdict(parser, "go two"));
            var whole = parser.Parse("go two five ahead");
            Assert.IsTrue(Fires(whole, "n_ahead", commands), "the next words complete n ahead");
            Assert.AreEqual("two five", Result(whole, "n_ahead").Value.GetSlot("n"));
        }

        [Test]
        public void A11_APairTakenDigitBeforeANumberSlotOneToTwoWide_DoesNotCommit()
        {
            var slots = new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 2) };
            var commands = new[] { Cmd("go_to", P("go", "to")), Cmd("n_ahead", P("{n}", "ahead")) };

            Assert.AreEqual(EagerCommitVerdict.None, Verdict(Build(slots, commands), "go two"));
        }
    }

    // Through the recogniser: debounce (A3) and eager flush (A10).
    public class VoxrCrossCommandSoundAlikeRecogniserTests
    {
        GameObject _go;
        VoxrCommandRecogniser _recogniser;
        readonly List<VoxrCommand> _fired = new List<VoxrCommand>();

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("CrossCommandSoundAlikeRecogniser");
            _recogniser = _go.AddComponent<VoxrCommandRecogniser>();
            _fired.Clear();
            _recogniser.OnCommandRecognised += cmd => _fired.Add(cmd);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                UnityEngine.Object.DestroyImmediate(_go);
        }

        static VoxrCommandDefinition Cmd(string intent, params string[] pattern) =>
            new VoxrCommandDefinition(intent, new[] { pattern });

        [Test]
        public void A3_SaidTwice_WithDebounce_SetFiresOnceWithTheRepeatsValue()
        {
            _recogniser.Configure(
                new[] { VoxrSlotDefinition.NumberSequence("b", minWords: 1, maxWords: 2) },
                new[] { Cmd("set", "set", "{b}"), Cmd("mode_weapons", "switch", "to", "weapons") }
            );
            _recogniser.BufferWindow = 0f;
            _recogniser.CommandCooldown = 5f;

            _recogniser.InjectText("set to three set three");

            Assert.AreEqual(1, _fired.Count, "set fires once");
            Assert.AreEqual("set", _fired[0].Intent);
            Assert.AreEqual("three", _fired[0].GetSlot("b"));
        }

        [Test]
        public void A10_Shape1_WordsArrivingInTwoResults_FireToBaseNowAndNotSetHeading()
        {
            _recogniser.Configure(
                new[] { VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3) },
                new[] { Cmd("set_heading", "set", "heading", "{heading}"), Cmd("to_base_now", "to", "base", "now") }
            );
            _recogniser.BufferWindow = 1.5f;
            _recogniser.CommandCooldown = 0f;
            _recogniser.EagerFlushOnCompleteMatch = true;

            _recogniser.InjectText("set heading one two to");
            Assert.AreEqual(0, _fired.Count, "set heading is not committed early");

            _recogniser.InjectText("base now");
            _recogniser.FlushPendingBuffer();

            Assert.AreEqual(1, _fired.Count);
            Assert.AreEqual("to_base_now", _fired[0].Intent);
        }

        [Test]
        public void A11_ASlotLedPattern_WordsArrivingInTwoResults_FireSquadMoveAndNotGoTo()
        {
            _recogniser.Configure(
                new[] { new VoxrSlotDefinition("squad", new[] { "two alpha", "bravo" }) },
                new[] { Cmd("go_to", "go", "to"), Cmd("squad_move", "{squad}", "move") }
            );
            _recogniser.BufferWindow = 1.5f;
            _recogniser.CommandCooldown = 0f;
            _recogniser.EagerFlushOnCompleteMatch = true;

            _recogniser.InjectText("go two");
            Assert.AreEqual(0, _fired.Count, "go to is not committed early");

            _recogniser.InjectText("alpha move");
            _recogniser.FlushPendingBuffer();

            Assert.AreEqual(1, _fired.Count);
            Assert.AreEqual("squad_move", _fired[0].Intent);
            Assert.AreEqual("two alpha", _fired[0].GetSlot("squad"));
        }
    }
}
