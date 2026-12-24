// ============================================================================
// Purpose:  Tests for sound-alike matching (sound-alike-matching requirements A1-A15)
// Layer:    Tests.Runtime
// Owns:     VoxrSoundAlikeMatchingTests, VoxrSoundAlikeEagerTests, VoxrSoundAlikeRecogniserTests (public classes)
// Depends:  VoxrCommandParser, VoxrCommandRecogniser, VoxrSoundAlikePair, VoxrNumberParser
// ============================================================================
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using VoXR.Commands;
// Both NUnit and UnityEngine.TestTools.Constraints export Is; only the latter adds
// AllocatingGCMemory, so it is the one aliased, as VoxrCommandParserTests does.
using Is = UnityEngine.TestTools.Constraints.Is;

namespace VoXR.Tests.Runtime
{
    // Parser-level behaviour. Each test name carries the criterion it proves.
    public class VoxrSoundAlikeMatchingTests
    {
        // The recogniser's default minScore: a command "fires" here when the parser hands back
        // the intended command complete and at or above it, which is what the recogniser's own
        // gate asks of an utterance with no word data.
        const float FireGate = 0.6f;

        static VoxrCommandDefinition Cmd(string intent, params string[][] patterns) =>
            new VoxrCommandDefinition(intent, patterns);

        static string[] P(params string[] elements) => elements;

        static VoxrSoundAlikePair Pair(string written, string heard) =>
            new VoxrSoundAlikePair(written, heard);

        // The Long Burn's near-sound-alike pairs (design, Consumer pairs).
        static readonly VoxrSoundAlikePair[] LongBurnPairs =
        {
            Pair("four", "full"),
            Pair("full", "four"),
            Pair("four", "forward"),
            Pair("five", "fire"),
            Pair("one", "on"),
        };

        static VoxrSoundAlikeOptions WithPairs(params VoxrSoundAlikePair[] added) =>
            new VoxrSoundAlikeOptions(true, added, null);

        // The issue #219 grammar: `range to track {track}`, track four digits wide, no twin.
        static VoxrCommandParser Issue219Parser(VoxrSoundAlikeOptions options = null) =>
            new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) },
                new[] { Cmd("query_closure", P("range", "to", "track", "{track}")) },
                soundAlikes: options
            );

        // A grammar reproducing each survey C1 utterance's pattern and slot widths.
        static VoxrSlotDefinition[] LongBurnSlots() =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4),
                VoxrSlotDefinition.NumberSequence("range", minWords: 1, maxWords: 2),
                VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("mark", minWords: 1, maxWords: 2),
            };

        static VoxrCommandDefinition[] LongBurnCommands() =>
            new[]
            {
                Cmd("query_closure", P("range", "to", "track", "{track}")),
                Cmd("match_velocity", P("match", "velocity", "track", "{track}")),
                Cmd(
                    "close_to",
                    P("close", "to", "{range}", "clicks", "on", "track", "{track}"),
                    P("close", "to", "{range}")
                ),
                Cmd(
                    "heading",
                    P("heading", "{heading}", "plus", "{mark}"),
                    P("heading", "{heading}", "minus", "{mark}")
                ),
                Cmd("full_stop", P("full", "stop")),
                Cmd("ahead_forward", P("ahead", "forward")),
                Cmd("cease_fire", P("cease", "fire")),
            };

        // A parser with the definitions it was built from, so a test can ask what the recogniser
        // would fire.
        sealed class Grammar
        {
            readonly VoxrCommandDefinition[] _commands;
            readonly VoxrCommandParser _parser;

            internal Grammar(
                VoxrSlotDefinition[] slots,
                VoxrCommandDefinition[] commands,
                VoxrSoundAlikeOptions options = null
            )
            {
                _commands = commands;
                _parser = new VoxrCommandParser(slots, commands, soundAlikes: options);
            }

            // The first result of the intent, when it is complete and clears the gate; null
            // when there is none.
            internal VoxrCommand? Fired(string text, string intent)
            {
                foreach (var result in _parser.Parse(text))
                {
                    var cmd = result.Command;
                    if (cmd.Intent != intent)
                        continue;

                    var definition = Array.Find(_commands, c => c.Intent == intent);
                    return cmd.Score >= FireGate && !VoxrCommandParser.HasUnfilledRequiredSlot(cmd, definition)
                        ? cmd
                        : (VoxrCommand?)null;
                }
                return null;
            }
        }

        static Grammar LongBurnGrammar(bool withLongBurnPairs) =>
            new Grammar(
                LongBurnSlots(),
                LongBurnCommands(),
                withLongBurnPairs ? WithPairs(LongBurnPairs) : null
            );

        // ---------- A1: issue #219 fires with no consumer change ----------

        [TestCase("range to track one to four four", "one two four four")]
        [TestCase("range to track one to zero one", "one two zero one")]
        public void A1_Issue219_FiresWithTheTrackNormalised(string heard, string track)
        {
            var parser = Issue219Parser();

            var results = parser.Parse(heard);

            Assert.AreEqual(1, results.Length, $"\"{heard}\" fires one command");
            Assert.AreEqual("query_closure", results[0].Command.Intent);
            Assert.AreEqual(track, results[0].Command.GetSlot("track"));
            Assert.AreEqual(1f, results[0].Command.Score, "every element matched");
        }

        // ---------- A2: every survey C1 transcript, both configurations ----------

        // Built-in pairs alone fix the to/two transcripts, so these fire in both configurations.
        [TestCase("range to track one to four four", "query_closure", "track", "one two four four")]
        [TestCase("range to track one to zero one", "query_closure", "track", "one two zero one")]
        [TestCase("match velocity track one to eight eight", "match_velocity", "track", "one two eight eight")]
        public void A2_C1_TwoHeardAsTo_FiresWithAndWithoutTheLongBurnPairs(
            string heard,
            string intent,
            string slot,
            string digits
        )
        {
            foreach (bool withPairs in new[] { true, false })
            {
                var cmd = LongBurnGrammar(withPairs).Fired(heard, intent);

                Assert.IsTrue(cmd.HasValue, $"\"{heard}\" fires {intent} (Long Burn pairs: {withPairs})");
                Assert.AreEqual(digits, cmd.Value.GetSlot(slot));
            }
        }

        // The near sound-alikes: each fires only once The Long Burn's pairs are added.
        [TestCase("close two three clicks on track one two four full", "close_to", "track", "one two four four")]
        [TestCase("close two five clicks on track one two zero on", "close_to", "track", "one two zero one")]
        [TestCase("heading two two fire plus zero five", "heading", "heading", "two two five")]
        [TestCase("heading one three five minus forward zero", "heading", "mark", "four zero")]
        [TestCase("match velocity track one two full four", "match_velocity", "track", "one two four four")]
        [TestCase("range to track one forward zero zero", "query_closure", "track", "one four zero zero")]
        public void A2_C1_NearSoundAlike_FiresOnlyWithTheLongBurnPairs(
            string heard,
            string intent,
            string slot,
            string digits
        )
        {
            var withPairs = LongBurnGrammar(true).Fired(heard, intent);
            Assert.IsTrue(withPairs.HasValue, $"\"{heard}\" fires {intent} with the pairs added");
            Assert.AreEqual(digits, withPairs.Value.GetSlot(slot), "its digits normalised");

            Assert.IsFalse(
                LongBurnGrammar(false).Fired(heard, intent).HasValue,
                $"\"{heard}\" still does not fire {intent} without them"
            );
        }

        [Test]
        public void A2_C1_SlotStart_HeadingOneThreeFiveMinusForwardZero_ReadsTheMarkFromItsFirstWord()
        {
            var cmd = LongBurnGrammar(true).Fired("heading one three five minus forward zero", "heading");

            Assert.IsTrue(cmd.HasValue);
            Assert.AreEqual(1, cmd.Value.MatchedPatternIndex, "the minus pattern");
            Assert.AreEqual("one three five", cmd.Value.GetSlot("heading"));
            Assert.AreEqual(
                "four zero",
                cmd.Value.GetSlot("mark"),
                "a sound-alike first in the run, with a true digit after it"
            );
        }

        // The survey's 2026-10-16 "close two fire" (five heard as fire, to as two) is the one C1
        // row the guards keep out: once the literal takes "two", "fire" is a run of one
        // sound-alike with no true digit beside it, which guard (a) never reads as a number.
        [Test]
        public void A2_C1_CloseTwoFire_DoesNotFire_GuardAKeepsALoneSoundAlikeOut()
        {
            Assert.IsFalse(
                LongBurnGrammar(true).Fired("close two fire", "close_to").HasValue,
                "guard (a): \"fire\" alone after the literal is never a number"
            );
        }

        // No reading lets a required literal decline its pair so that its heard word joins the
        // number run after it. Read so, "close two to" would fire range "two two" at 0.67; the
        // exact reading's range "two" at 0.5 is kept, as with the switch off.
        [Test]
        public void A2_CloseTwoTo_TheRequiredLiteralNeverGivesItsWordToTheRun()
        {
            var parser = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("range", minWords: 1, maxWords: 2) },
                new[] { Cmd("close_to", P("close", "to", "{range}")) }
            );

            var results = parser.Parse("close two to");

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual("two", results[0].Command.GetSlot("range"), "not \"two two\"");
            Assert.AreEqual(0.5f, results[0].Command.Score, 1e-6f, "below the gate: it does not fire");
        }

        // ---------- A3: the literal side replaces twins ----------

        static VoxrSlotDefinition[] TwinSlots() =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4),
                VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("range", minWords: 1, maxWords: 2),
                new VoxrSlotDefinition("pdc_mode", new[] { "auto", "manual" }),
            };

        // Each C2 phrase: its original pattern, the hand-written twin, and a transcript in which
        // the decoder returned "two" (or "four") for the literal.
        static readonly object[] C2Cases =
        {
            new object[] { "query_closure", P("range", "to", "track", "{track}"), P("range", "two", "track", "{track}"), "range two track one two four four" },
            new object[] { "orient", P("orient", "to", "heading", "{heading}"), P("orient", "two", "heading", "{heading}"), "orient two heading two seven zero" },
            new object[] { "time_to_overshoot", P("time", "to", "overshoot"), P("time", "two", "overshoot"), "time two overshoot" },
            new object[] { "close_to", P("close", "to", "{range}", "clicks"), P("close", "two", "{range}", "clicks"), "close two three clicks" },
            new object[] { "set_pdc", P("set", "p", "d", "c", "to", "{pdc_mode}"), P("set", "p", "d", "c", "two", "{pdc_mode}"), "set p d c two auto" },
            new object[] { "full_stop", P("full", "stop"), P("four", "stop"), "four stop" },
        };

        // "four stop" needs The Long Burn's full→four; the to/two phrases need nothing added.
        static VoxrSoundAlikeOptions C2Options => WithPairs(Pair("full", "four"));

        [TestCaseSource(nameof(C2Cases))]
        public void A3_C2_FiresWithoutTheTwin(string intent, string[] original, string[] twin, string heard)
        {
            var grammar = new Grammar(TwinSlots(), new[] { Cmd(intent, original) }, C2Options);

            var cmd = grammar.Fired(heard, intent);

            Assert.IsTrue(cmd.HasValue, $"\"{heard}\" fires {intent} with no twin pattern");
            Assert.AreEqual(0, cmd.Value.MatchedPatternIndex);
            Assert.AreEqual(1f, cmd.Value.Score);
        }

        [TestCaseSource(nameof(C2Cases))]
        public void A3_C2_WithTheTwinKept_TheExactTwinWinsTheTie(
            string intent,
            string[] original,
            string[] twin,
            string heard
        )
        {
            // Original registered first: without the fewer-substitutions key the two tie on
            // every key and registration order would give the win to the original.
            var grammar = new Grammar(TwinSlots(), new[] { Cmd(intent, original, twin) }, C2Options);

            var cmd = grammar.Fired(heard, intent);

            Assert.IsTrue(cmd.HasValue);
            Assert.AreEqual(1, cmd.Value.MatchedPatternIndex, "the twin matches exactly and wins");
        }

        // Switched on, the heard text parses as it does switched off: the same commands, scores
        // and slots. A sound-alike may add a match, never take the words of the one the exact
        // matcher made: where an exact match existed, it still wins (design, Dynamics and
        // failure modes).
        static VoxrCommandResult[] ParsesAsSwitchedOff(
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition command,
            string heard,
            VoxrSoundAlikePair livePair,
            IRegisteredSlotNames registeredSlots = null
        )
        {
            var on = new VoxrCommandParser(slots, new[] { command }, registeredSlots: registeredSlots);
            var off = new VoxrCommandParser(
                slots,
                new[] { command },
                registeredSlots: registeredSlots,
                soundAlikes: VoxrSoundAlikeOptions.Off
            );
            CollectionAssert.Contains(
                on.SoundAlikes.LivePairs,
                livePair,
                $"the pair {livePair} is live, so only the rule under test keeps the exact reading"
            );

            var expected = off.Parse(heard);
            var actual = on.Parse(heard);

            Assert.AreEqual(expected.Length, actual.Length, $"\"{heard}\" gives as many commands");
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i].Command.Intent, actual[i].Command.Intent);
                Assert.AreEqual(expected[i].Command.Score, actual[i].Command.Score, 0f);
                CollectionAssert.AreEqual(
                    Array.ConvertAll(expected[i].Command.Slots, slot => slot.ToString()),
                    Array.ConvertAll(actual[i].Command.Slots, slot => slot.ToString())
                );
            }
            return actual;
        }

        static VoxrSlotDefinition[] OptionalLiteralSlots() =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 2),
                VoxrSlotDefinition.NumberSequence("range", minWords: 1, maxWords: 2),
                VoxrSlotDefinition.NumberSequence("a", minWords: 1, maxWords: 3),
                new VoxrSlotDefinition("unit", new[] { "degrees", "won" }),
            };

        // An optional literal may take a heard word through a pair, and a pattern that took one
        // is also matched exactly. In each case below the reading that leaves the literal out, as
        // the switched-off matcher leaves it, scores at least as high, so it is the one returned.
        // The slot reads the digit (null: no slot to read).
        static readonly object[] OptionalLiteralCases =
        {
            new object[] { P("turn", "?to", "{heading}"), "turn two seven zero", Pair("to", "two"), "heading", "two seven zero" },
            new object[] { P("wait", "?for", "{n}", "seconds"), "wait four seconds", Pair("for", "four"), "n", "four" },
            new object[] { P("close", "?to", "{range}", "clicks"), "close two three clicks", Pair("to", "two"), "range", "two three" },
            new object[] { P("set", "{unit}", "?for", "{a}", "now"), "set won four now", Pair("for", "four"), "a", "four" },
            new object[] { P("set", "?too", "to", "now"), "set to now to now", Pair("too", "to"), null, null },
        };

        [TestCaseSource(nameof(OptionalLiteralCases))]
        public void A3_LiteralSide_OptionalLiteral_LeavesAWordTheRestOfThePatternMatchesExactly(
            string[] pattern,
            string heard,
            VoxrSoundAlikePair livePair,
            string slot,
            string digits
        )
        {
            var results = ParsesAsSwitchedOff(OptionalLiteralSlots(), Cmd("set", pattern), heard, livePair);

            Assert.AreEqual(1f, results[0].Command.Score, "every element the pattern needs matched");
            if (slot != null)
                Assert.AreEqual(digits, results[0].Command.GetSlot(slot));
        }

        [Test]
        public void A3_LiteralSide_OptionalLiteral_StillTakesAPairWithNothingExactAfterIt()
        {
            // "two" is in the grammar through {n}, which nothing in `switch ?to weapons` asks for.
            var grammar = new Grammar(
                new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3) },
                new[] { Cmd("mode_weapons", P("switch", "?to", "weapons")), Cmd("dial", P("dial", "{n}")) }
            );

            var cmd = grammar.Fired("switch two weapons", "mode_weapons");

            Assert.IsTrue(cmd.HasValue);
            Assert.AreEqual(1f, cmd.Value.Score, "the optional literal took \"two\" as \"to\"");
        }

        static VoxrSlotDefinition[] PairWinsSlots() =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 1),
                VoxrSlotDefinition.NumberSequence("range", minWords: 1, maxWords: 2),
                new VoxrSlotDefinition("weapon", new[] { "rifle", "two handed sword" }),
            };

        // The same patterns where the reading through the pair scores higher: with the literal
        // left out, the slot reads the extra word and the pattern falls short. Each fires as the
        // hand-written twin, with the optional literal written as the word heard, fires today.
        static readonly object[] OptionalLiteralPairWinsCases =
        {
            new object[] { P("turn", "?to", "{heading}"), P("turn", "?two", "{heading}"), "turn two two seven zero", "heading", "two seven zero" },
            new object[] { P("wait", "?for", "{n}", "seconds"), P("wait", "?four", "{n}", "seconds"), "wait four four seconds", "n", "four" },
            new object[] { P("close", "?to", "{range}", "clicks"), P("close", "?two", "{range}", "clicks"), "close two two three clicks", "range", "two three" },
            new object[] { P("switch", "?to", "{weapon}"), P("switch", "?two", "{weapon}"), "switch two rifle", "weapon", "rifle" },
        };

        [TestCaseSource(nameof(OptionalLiteralPairWinsCases))]
        public void A3_LiteralSide_OptionalLiteral_TakesThePairWhereThatReadingScoresHigher(
            string[] pattern,
            string[] twin,
            string heard,
            string slot,
            string value
        )
        {
            var original = new VoxrCommandParser(PairWinsSlots(), new[] { Cmd("set", pattern) }).Parse(heard);
            var throughTwin = new VoxrCommandParser(
                PairWinsSlots(),
                new[] { Cmd("set", twin) },
                soundAlikes: VoxrSoundAlikeOptions.Off
            ).Parse(heard);

            Assert.AreEqual(1, original.Length, $"\"{heard}\" fires one command");
            Assert.AreEqual(1f, original[0].Command.Score, "every element matched");
            Assert.AreEqual(value, original[0].Command.GetSlot(slot));
            Assert.AreEqual(throughTwin[0].Command.Score, original[0].Command.Score, 0f, "as the twin scores");
            Assert.AreEqual(throughTwin[0].Command.GetSlot(slot), original[0].Command.GetSlot(slot));
        }

        static VoxrSlotDefinition[] NumberRunSlots() =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("c", minWords: 3, maxWords: 3),
                new VoxrSlotDefinition("place", new[] { "home" }),
            };

        // The optional literal takes the first digit through its pair, which leaves the number run
        // a word short, and the exact reading cannot read the run's last word, a sound-alike, as
        // a digit. Only the reading with optional literals exact and pairs everywhere else fills
        // the slot: the last digit was heard as its sound-alike, as in issue #219.
        static readonly object[] OptionalLiteralRunNeedsCases =
        {
            new object[] { P("turn", "?to", "{heading}"), "turn two seven to", "heading", "two seven two" },
            new object[] { P("go", "?too", "{?place}", "{c}"), "go two one too", "c", "two one two" },
        };

        [TestCaseSource(nameof(OptionalLiteralRunNeedsCases))]
        public void A3_LiteralSide_OptionalLiteral_LeavesTheDigitANumberRunNeeds(
            string[] pattern,
            string heard,
            string slot,
            string value
        )
        {
            var cmd = new Grammar(NumberRunSlots(), new[] { Cmd("set", pattern) }).Fired(heard, "set");

            Assert.IsTrue(cmd.HasValue, $"\"{heard}\" fires");
            Assert.AreEqual(1f, cmd.Value.Score, "every element the pattern needs matched");
            Assert.AreEqual(value, cmd.Value.GetSlot(slot));
        }

        // The required "to" takes "two" through its pair, and run a, past an optional element
        // guard (b) does not look beyond, can read the later "to" as a digit. Each pattern beside
        // its hand-written twin, with the literal written as the word heard.
        static readonly object[] RequiredLiteralBeforeARunCases =
        {
            new object[] { P("go", "to", "{a}", "?please", "to", "{b}"), P("go", "two", "{a}", "?please", "to", "{b}") },
            new object[] { P("go", "to", "{a}", "{?unit}", "to", "{b}"), P("go", "two", "{a}", "{?unit}", "to", "{b}") },
        };

        const string RequiredLiteralBeforeARunHeard = "go two one to four";

        static string[] SlotTexts(VoxrCommand cmd) => Array.ConvertAll(cmd.Slots, slot => slot.ToString());

        [TestCaseSource(nameof(RequiredLiteralBeforeARunCases))]
        public void A3_LiteralSide_RequiredLiteral_KeepsItsPairWhereTheRunWouldTakeALaterLiteralsWord(
            string[] pattern,
            string[] twin
        )
        {
            var cmd = new Grammar(GuardBSlots(), new[] { Cmd("go", pattern) })
                .Fired(RequiredLiteralBeforeARunHeard, "go");
            var throughTwin = new Grammar(GuardBSlots(), new[] { Cmd("go", twin) }, VoxrSoundAlikeOptions.Off)
                .Fired(RequiredLiteralBeforeARunHeard, "go");

            Assert.IsTrue(cmd.HasValue, $"\"{RequiredLiteralBeforeARunHeard}\" fires");
            Assert.AreEqual(1f, cmd.Value.Score, "every element the pattern needs matched");
            CollectionAssert.AreEqual(new[] { "a=one", "b=four" }, SlotTexts(cmd.Value));
            Assert.IsTrue(throughTwin.HasValue, "the twin fires");
            Assert.AreEqual(throughTwin.Value.Score, cmd.Value.Score, 0f, "as the twin scores");
            CollectionAssert.AreEqual(SlotTexts(throughTwin.Value), SlotTexts(cmd.Value));
        }

        // The construction-time report names a twin the table covers. Keeping it or pruning it
        // leaves what the parser reads unchanged.
        [TestCaseSource(nameof(RequiredLiteralBeforeARunCases))]
        public void A3_ATwinKeptBesideTheOriginal_ReadsAsTheOriginalAlone(string[] pattern, string[] twin)
        {
            var alone = new VoxrCommandParser(GuardBSlots(), new[] { Cmd("go", pattern) })
                .Parse(RequiredLiteralBeforeARunHeard);
            var withTwin = new VoxrCommandParser(GuardBSlots(), new[] { Cmd("go", pattern, twin) })
                .Parse(RequiredLiteralBeforeARunHeard);

            Assert.AreEqual(alone.Length, withTwin.Length, "as many commands");
            for (int i = 0; i < alone.Length; i++)
            {
                Assert.AreEqual(alone[i].Command.Intent, withTwin[i].Command.Intent);
                Assert.AreEqual(alone[i].Command.Score, withTwin[i].Command.Score, 0f);
                CollectionAssert.AreEqual(SlotTexts(alone[i].Command), SlotTexts(withTwin[i].Command));
            }
        }

        // ---------- A4: guard (a) ----------

        static Grammar DialGrammar(int minWords = 1, int maxWords = 4) =>
            new Grammar(
                new[] { VoxrSlotDefinition.NumberSequence("n", minWords, maxWords) },
                new[]
                {
                    Cmd("dial", P("dial", "{n}")),
                    Cmd("mode_weapons", P("switch", "to", "weapons")),
                }
            );

        [TestCase("dial to")]
        [TestCase("dial to to")]
        public void A4_GuardA_SoundAlikesAlone_AreNeverANumber(string heard)
        {
            Assert.IsFalse(DialGrammar().Fired(heard, "dial").HasValue, $"\"{heard}\" holds no digit");
        }

        [TestCase("dial to one", "two one")]
        [TestCase("dial one to", "one two")]
        [TestCase("dial one to to five", "one two two five")]
        public void A4_GuardA_ASoundAlikeNextToADigit_ReadsAsItsDigit(string heard, string digits)
        {
            var cmd = DialGrammar().Fired(heard, "dial");

            Assert.IsTrue(cmd.HasValue);
            Assert.AreEqual(digits, cmd.Value.GetSlot("n"));
        }

        // ---------- A5: guard (b) ----------

        [Test]
        public void A5_GuardB_SetOneToFour_KeepsToForTheLiteral()
        {
            var grammar = new Grammar(
                new[]
                {
                    VoxrSlotDefinition.NumberSequence("a", minWords: 1, maxWords: 3),
                    VoxrSlotDefinition.NumberSequence("b", minWords: 1, maxWords: 3),
                },
                new[] { Cmd("set", P("set", "{a}", "to", "{b}")) }
            );

            var cmd = grammar.Fired("set one to four", "set");

            Assert.IsTrue(cmd.HasValue);
            Assert.AreEqual("one", cmd.Value.GetSlot("a"));
            Assert.AreEqual("four", cmd.Value.GetSlot("b"));
        }

        // Guard (b) refuses only the word of the element right after the slot. Past an optional
        // element or a slot, the run may take a word a later element asks for; the pattern is then
        // also matched exactly, and that reading scores higher and is the one returned. Each
        // utterance below matches exactly with the switch off, so switched on it must fire the
        // same command. The design promises it in Dynamics and failure modes: where an exact
        // match existed, it still wins.
        static VoxrCommand FiresAsSwitchedOff(
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition command,
            string heard
        )
        {
            CollectionAssert.Contains(
                new VoxrCommandParser(slots, new[] { command }).SoundAlikes.LivePairs,
                Pair("two", "to"),
                "\"to\" may stand for a digit here, so only guard (b) keeps it out of the run"
            );

            var off = new Grammar(slots, new[] { command }, VoxrSoundAlikeOptions.Off).Fired(heard, command.Intent);
            var on = new Grammar(slots, new[] { command }).Fired(heard, command.Intent);

            Assert.IsTrue(off.HasValue, $"the exact matcher fires \"{heard}\"");
            Assert.IsTrue(on.HasValue, $"switched on, \"{heard}\" still fires");
            Assert.AreEqual(off.Value.Score, on.Value.Score, 0f);
            CollectionAssert.AreEqual(
                Array.ConvertAll(off.Value.Slots, slot => slot.ToString()),
                Array.ConvertAll(on.Value.Slots, slot => slot.ToString())
            );
            return on.Value;
        }

        static VoxrSlotDefinition[] GuardBSlots() =>
            new[]
            {
                VoxrSlotDefinition.NumberSequence("a", minWords: 1, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("b", minWords: 1, maxWords: 3),
                new VoxrSlotDefinition("unit", new[] { "degrees", "clicks" }),
            };

        [Test]
        public void A5_GuardB_PastAnOptionalLiteral_SetOneToFourKeepsToForTheLiteral()
        {
            var cmd = FiresAsSwitchedOff(
                GuardBSlots(),
                Cmd("set", P("set", "{a}", "?please", "to", "{b}")),
                "set one to four"
            );

            Assert.AreEqual("one", cmd.GetSlot("a"));
            Assert.AreEqual("four", cmd.GetSlot("b"));
        }

        // An optional enumerated slot, and an optional number slot, which asks for no word itself.
        [TestCase("{?unit}", "{b}", "set one to four")]
        [TestCase("{?b}", "{unit}", "set one to degrees")]
        public void A5_GuardB_PastAnOptionalSlot_SetOneToKeepsToForTheLiteral(
            string optionalSlot,
            string lastSlot,
            string heard
        )
        {
            var cmd = FiresAsSwitchedOff(
                GuardBSlots(),
                Cmd("set", P("set", "{a}", optionalSlot, "to", lastSlot)),
                heard
            );

            Assert.AreEqual("one", cmd.GetSlot("a"));
        }

        [Test]
        public void A5_GuardB_AnEnumeratedValueStartingWithTo_GoOneToBaseKeepsToForTheSlot()
        {
            var slots = new[]
            {
                VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3),
                new VoxrSlotDefinition("place", new[] { "to base", "home" }),
            };

            var cmd = FiresAsSwitchedOff(slots, Cmd("go", P("go", "{n}", "{place}")), "go one to base");

            Assert.AreEqual("one", cmd.GetSlot("n"));
            Assert.AreEqual("to base", cmd.GetSlot("place"));
        }

        [Test]
        public void A5_GuardB_AnEnumeratedAliasStartingWithTo_GoOneToBaseKeepsToForTheSlot()
        {
            var slots = new[]
            {
                VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3),
                new VoxrSlotDefinition(
                    "place",
                    new[] { "base", "home" },
                    new Dictionary<string, string> { { "to base", "base" } }
                ),
            };

            var cmd = FiresAsSwitchedOff(slots, Cmd("go", P("go", "{n}", "{place}")), "go one to base");

            Assert.AreEqual("one", cmd.GetSlot("n"));
            Assert.AreEqual("base", cmd.GetSlot("place"));
        }

        // The matcher goes on past a required slot it misses, so the literal after that slot can
        // still match next, and the exact reading, which leaves "to" for it, outscores the run
        // that took it. With a resolver registered the missed slot costs nothing and the exact
        // reading scores 1.0; without one it scores less. Either way it has to come back
        // unchanged.
        [TestCase("{unit}", "{b}", null)]
        [TestCase("{unit}", "{b}", "unit")]
        [TestCase("{b}", "{c}", null)]
        [TestCase("{b}", "{c}", "b")]
        public void A5_GuardB_PastARequiredSlot_SetOneToFourKeepsToForTheLiteral(
            string missedSlot,
            string lastSlot,
            string resolvedSlot
        )
        {
            var slots = new[]
            {
                VoxrSlotDefinition.NumberSequence("a", minWords: 1, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("b", minWords: 1, maxWords: 3),
                VoxrSlotDefinition.NumberSequence("c", minWords: 1, maxWords: 3),
                new VoxrSlotDefinition("unit", new[] { "degrees", "clicks" }),
            };

            var results = ParsesAsSwitchedOff(
                slots,
                Cmd("set", P("set", "{a}", missedSlot, "to", lastSlot)),
                "set one to four",
                Pair("two", "to"),
                resolvedSlot == null ? null : new RegisteredSlotNames(new[] { resolvedSlot })
            );

            Assert.AreEqual(1, results.Length, "the command is read, not lost");
            Assert.AreEqual("one", results[0].Command.GetSlot("a"));
            Assert.AreEqual("four", results[0].Command.GetSlot(lastSlot.Trim('{', '}')));
        }

        // The other way round: the word a later literal asks for is a digit the speaker said, and
        // only the run that reads it as one completes the pattern.
        static readonly object[] GuardBLaterLiteralCases =
        {
            new object[] { P("set", "{a}", "{unit}", "to", "{b}"), "set one to degrees to four", new[] { "a=one two", "unit=degrees", "b=four" } },
            new object[] { P("dial", "{a}", "{b}", "to", "now"), "dial one to four five to now", new[] { "a=one two four", "b=five" } },
        };

        [TestCaseSource(nameof(GuardBLaterLiteralCases))]
        public void A5_GuardB_AWordALaterLiteralAsksFor_ReadsAsADigitWhereThatScoresHigher(
            string[] pattern,
            string heard,
            string[] slots
        )
        {
            var results = new VoxrCommandParser(GuardBSlots(), new[] { Cmd("set", pattern) }).Parse(heard);

            Assert.AreEqual(1, results.Length, $"\"{heard}\" fires one command");
            Assert.AreEqual(1f, results[0].Command.Score, "every element matched");
            CollectionAssert.AreEqual(slots, Array.ConvertAll(results[0].Command.Slots, slot => slot.ToString()));
        }

        // ---------- A6: guard (c) ----------

        [Test]
        public void A6_GuardC_ASoundAlikeTakesOneOfTheMaxWidthPlaces()
        {
            var cmd = DialGrammar(1, 3).Fired("dial one to three four", "dial");

            Assert.IsTrue(cmd.HasValue);
            Assert.AreEqual(
                "one two three",
                cmd.Value.GetSlot("n"),
                "with \"to\" counted the run is full at three, so \"four\" is left out"
            );
        }

        [Test]
        public void A6_GuardC_ASoundAlikeCountsTowardTheMinWidth()
        {
            var cmd = DialGrammar(3, 3).Fired("dial one to three", "dial");

            Assert.IsTrue(cmd.HasValue, "two true digits reach a min of three only with \"to\" counted");
            Assert.AreEqual("one two three", cmd.Value.GetSlot("n"));
        }

        [Test]
        public void A6_GuardC_ADigitPastTheCapDoesNotSupportASoundAlikeBeforeIt()
        {
            // Max one: "to" at the start could only lean on the digit after it, which the cap
            // leaves outside the run.
            Assert.IsFalse(DialGrammar(1, 1).Fired("dial to one", "dial").HasValue);
        }

        // ---------- A7: the value ----------

        [Test]
        public void A7_TheValueIsDigitWords_AndTheRawTextKeepsWhatWasHeard()
        {
            var cmd = Issue219Parser().Parse("range to track one to four four")[0].Command;

            Assert.AreEqual("one two four four", cmd.GetSlot("track"));
            Assert.AreEqual(1244, VoxrNumberParser.ParseDigitSequence(cmd.GetSlot("track")));
            Assert.AreEqual("range to track one to four four", cmd.RawText);
        }

        [Test]
        public void A7_TheHeardWordsConfidenceCountsLikeAnyOther()
        {
            var words = new[]
            {
                new VoxrWord("range", 0.9f, 0f, 0.1f),
                new VoxrWord("to", 0.9f, 0.1f, 0.2f),
                new VoxrWord("track", 0.9f, 0.2f, 0.3f),
                new VoxrWord("one", 0.9f, 0.3f, 0.4f),
                new VoxrWord("to", 0.35f, 0.4f, 0.5f),
                new VoxrWord("four", 0.9f, 0.5f, 0.6f),
                new VoxrWord("four", 0.9f, 0.6f, 0.7f),
            };

            var cmd = Issue219Parser().Parse("range to track one to four four", words)[0].Command;

            Assert.AreEqual(0.35f, cmd.Confidence, 1e-6f, "the heard \"to\" is the weakest word");
        }

        // ---------- A8: scoring and the tie-break ----------

        // The second case is charged for a leading word, so the parity holds below 1.0 too.
        [TestCase("range two track one two four four")]
        [TestCase("track range two track one two four four")]
        public void A8_ALiteralSoundAlikeScoresExactlyWhatTheTwinScores(string heard)
        {
            var slots = new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) };
            var throughSoundAlike = new VoxrCommandParser(
                slots,
                new[] { Cmd("query_closure", P("range", "to", "track", "{track}")) }
            );
            var throughTwin = new VoxrCommandParser(
                slots,
                new[] { Cmd("query_closure", P("range", "two", "track", "{track}")) }
            );

            Assert.AreEqual(
                throughTwin.Parse(heard)[0].Command.Score,
                throughSoundAlike.Parse(heard)[0].Command.Score,
                0f
            );
        }

        [Test]
        public void A8_ASlotSoundAlikeScoresExactlyWhatTheExactDigitsScore()
        {
            var parser = Issue219Parser();

            Assert.AreEqual(
                parser.Parse("range to track one two four four")[0].Command.Score,
                parser.Parse("range to track one to four four")[0].Command.Score,
                0f
            );
        }

        [Test]
        public void A8_AcrossIntents_TheExactMatchWinsWhereRegistrationOrderUsedTo()
        {
            var parser = new VoxrCommandParser(
                Array.Empty<VoxrSlotDefinition>(),
                new[]
                {
                    Cmd("go_to_base", P("go", "to", "base")),
                    Cmd("go_two_base", P("go", "two", "base")),
                }
            );

            Assert.AreEqual("go_two_base", parser.Parse("go two base")[0].Command.Intent);
            Assert.AreEqual("go_to_base", parser.Parse("go to base")[0].Command.Intent);
        }

        static VoxrCommandParser.MatchResult Candidate(int literalCount, int substitutions) =>
            new VoxrCommandParser.MatchResult
            {
                Score = 1f,
                ConsumedEndIdx = 4,
                LiteralCount = literalCount,
                MatchedRequired = 3,
                Substitutions = (ushort)substitutions,
            };

        [Test]
        public void A8_FewerSubstitutions_BreaksATieOnEveryOtherKey()
        {
            Assert.AreEqual(
                VoxrCommandParser.CandidateOrder.Better,
                VoxrCommandParser.CompareCandidate(Candidate(2, 0), 0, 1f, 0, 4, 2, 0, 1)
            );
            Assert.AreEqual(
                VoxrCommandParser.CandidateOrder.Worse,
                VoxrCommandParser.CompareCandidate(Candidate(2, 1), 0, 1f, 0, 4, 2, 0, 0)
            );
            Assert.AreEqual(
                VoxrCommandParser.CandidateOrder.Tied,
                VoxrCommandParser.CompareCandidate(Candidate(2, 1), 0, 1f, 0, 4, 2, 0, 1)
            );
        }

        [Test]
        public void A8_FewerSubstitutions_NeverOverridesAnExistingKey()
        {
            Assert.AreEqual(
                VoxrCommandParser.CandidateOrder.Better,
                VoxrCommandParser.CompareCandidate(Candidate(3, 2), 0, 1f, 0, 4, 2, 0, 0),
                "the higher literal count still wins, however many sound-alikes it took"
            );
        }

        [Test]
        public void A8_TwoReadingsOfOnePatternTie_TheExactReadingWins()
        {
            // Both readings score 1.0: "two" taken for "to" leaves range "three", and with the
            // literal left out range reads "two three".
            var parser = new VoxrCommandParser(
                PairWinsSlots(),
                new[] { Cmd("close", P("close", "?to", "{range}", "clicks")) }
            );

            var results = parser.Parse("close two three clicks");

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1f, results[0].Command.Score);
            Assert.AreEqual("two three", results[0].Command.GetSlot("range"), "the exact reading");
        }

        [Test]
        public void A8_AReadingTheComparatorRefuses_NeverBeatsAnAdmittedExactReading()
        {
            // Through the pair, {?a} reads "too three seven" and its credit lifts the score to 0.5,
            // but "too" and "now" are then both missed against one matched: no candidate. The
            // exact reading scores 0.4 with "too" matched, and is the one returned.
            var results = ParsesAsSwitchedOff(
                OptionalLiteralSlots(),
                Cmd("set", P("set", "{?a}", "{?unit}", "too", "now")),
                "set too three seven",
                Pair("two", "too")
            );

            Assert.AreEqual(1, results.Length, "the command is read, not lost");
        }

        static VoxrCommandParser GoToDialParser() =>
            new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("d", minWords: 1, maxWords: 3) },
                new[] { Cmd("go", P("go", "?to", "{d}", "now")) }
            );

        [Test]
        public void A8_TheOptionalExactReadingTiesTheAllPairsReading_TheOneWithFewerSubstitutionsWins()
        {
            // Both readings score 1.0. Through every pair, "?to" takes "two" and the run reads
            // "one to" as "one two": two substitutions. With the optional literal exact, the run
            // reads "two one to" as "two one two": one. The exact reading misses "now".
            var results = GoToDialParser().Parse("go two one to now");

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1f, results[0].Command.Score);
            Assert.AreEqual("two one two", results[0].Command.GetSlot("d"), "the optional-exact reading");
        }

        [Test]
        public void A8_TwoPairReadingsTieOnScoreAndSubstitutions_TheAllPairsReadingWins()
        {
            // Through every pair, "?two" takes "to" and {a} reads "zero". With the optional
            // literal exact, {a} reads "to zero" as "two zero". Each scores 1.0 with one
            // substitution, and the all-pairs reading is kept, as the twin `set ?to {a}` reads.
            var slots = new[] { VoxrSlotDefinition.NumberSequence("a", minWords: 1, maxWords: 3) };
            var weapons = Cmd("mode_weapons", P("switch", "to", "weapons"));
            var results = new VoxrCommandParser(slots, new[] { Cmd("set", P("set", "?two", "{a}")), weapons })
                .Parse("set to zero");
            var throughTwin = new VoxrCommandParser(
                slots,
                new[] { Cmd("set", P("set", "?to", "{a}")), weapons },
                soundAlikes: VoxrSoundAlikeOptions.Off
            ).Parse("set to zero");

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1f, results[0].Command.Score);
            Assert.AreEqual("zero", results[0].Command.GetSlot("a"), "the all-pairs reading");
            Assert.AreEqual(throughTwin[0].Command.GetSlot("a"), results[0].Command.GetSlot("a"));
        }

#if UNITY_EDITOR
        [Test]
        public void A16_TheDebugRecordCarriesTheReadingReturned()
        {
            var parser = new VoxrCommandParser(
                PairWinsSlots(),
                new[]
                {
                    Cmd("turn", P("turn", "?to", "{heading}")),
                    Cmd("close", P("close", "?to", "{range}", "clicks")),
                }
            );

            parser.Parse("turn two two seven zero");
            var throughPair = parser.LastParseDiagnostics[0].Substitutions;
            Assert.AreEqual(1, throughPair.Length, "the reading through the pair won");
            Assert.AreEqual("two", throughPair[0].Heard);
            Assert.AreEqual("to", throughPair[0].Written);
            Assert.AreEqual(1, throughPair[0].Position);

            parser.Parse("close two three clicks");
            CollectionAssert.IsEmpty(
                parser.LastParseDiagnostics[0].Substitutions,
                "the exact reading won the tie and took no pair"
            );

            parser.Parse("turn two seven zero");
            CollectionAssert.IsEmpty(
                parser.LastParseDiagnostics[0].Substitutions,
                "the exact reading scored higher"
            );
        }

        [Test]
        public void A16_TheDebugRecordCarriesTheOptionalExactReading()
        {
            var parser = GoToDialParser();

            parser.Parse("go two one to now");
            var substitutions = parser.LastParseDiagnostics[0].Substitutions;

            Assert.AreEqual(1, substitutions.Length, "the literal took no pair; the run took one");
            Assert.AreEqual("to", substitutions[0].Heard);
            Assert.AreEqual("two", substitutions[0].Written);
            Assert.AreEqual(3, substitutions[0].Position);
        }

        [Test]
        public void A16_TheDebugRecordCarriesTheRunExactReading()
        {
            var parser = new VoxrCommandParser(
                GuardBSlots(),
                new[] { Cmd("go", P("go", "to", "{a}", "?please", "to", "{b}")) }
            );

            parser.Parse(RequiredLiteralBeforeARunHeard);
            var substitutions = parser.LastParseDiagnostics[0].Substitutions;

            Assert.AreEqual(1, substitutions.Length, "the literal took a pair; the run took none");
            Assert.AreEqual("two", substitutions[0].Heard);
            Assert.AreEqual("to", substitutions[0].Written);
            Assert.AreEqual(1, substitutions[0].Position);
        }
#endif

        // ---------- A9: one predicate everywhere (parse side; the eager checks are below) ----------

        [Test]
        public void A9_StartWords_APatternThatCanStartWithToCanStartWithTwo()
        {
            // `to base now` cannot be read from "to" alone, so only the start-word set can stop
            // cease_fire being charged for the word after it. The number slot is what puts "two"
            // in the grammar without making it a start word of its own.
            var parser = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3) },
                new[]
                {
                    Cmd("cease_fire", P("cease", "fire")),
                    Cmd("go_to_base", P("to", "base", "now")),
                    Cmd("dial", P("dial", "{n}")),
                }
            );

            Assert.AreEqual(
                parser.Parse("cease fire to")[0].Command.Score,
                parser.Parse("cease fire two")[0].Command.Score,
                0f,
                "\"two\" can begin `to base now`, so it is not left unexplained"
            );
        }

        // ---------- A10: live pairs ----------

        [Test]
        public void A10_APairIsLiveOnlyWhenBothWordsAreInTheGrammar()
        {
            var withDigits = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3) },
                new[] { Cmd("mode_weapons", P("switch", "to", "weapons")), Cmd("dial", P("dial", "{n}")) }
            );
            var wordsOnly = new VoxrCommandParser(
                Array.Empty<VoxrSlotDefinition>(),
                new[] { Cmd("mode_weapons", P("switch", "to", "weapons")) }
            );

            CollectionAssert.AreEquivalent(
                new[] { Pair("two", "to"), Pair("to", "two") },
                withDigits.SoundAlikes.LivePairs
            );
            Assert.AreEqual(1, withDigits.Parse("switch two weapons").Length);

            CollectionAssert.IsEmpty(wordsOnly.SoundAlikes.LivePairs, "\"two\" is no grammar word here");
            Assert.AreEqual(
                0,
                wordsOnly.Parse("switch two weapons").Length,
                "a built-in pair whose words are not both in the grammar has no effect"
            );
        }

        [Test]
        public void A10_TheDoubledDigitPhrasesLeaveTheLivePairsUnchanged()
        {
            var parser = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3) },
                new[] { Cmd("mode_weapons", P("switch", "to", "weapons")), Cmd("dial", P("dial", "{n}")) }
            );
            string[] doubled =
            {
                "zero zero", "one one", "two two", "three three", "four four",
                "five five", "six six", "seven seven", "eight eight", "nine nine",
            };

            var entries = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match entry in Regex.Matches(parser.GenerateGrammarJson(), "\"([^\"]*)\""))
                entries.Add(entry.Groups[1].Value);
            foreach (string phrase in doubled)
                Assert.IsTrue(entries.Contains(phrase), $"\"{phrase}\" is a grammar entry");
            entries.ExceptWith(doubled);

            CollectionAssert.AreEquivalent(
                VoxrSoundAlikeTable.Build(VoxrSoundAlikeOptions.Default, entries).LivePairs,
                parser.SoundAlikes.LivePairs,
                "the grammar without the doubled-digit phrases has the same live pairs"
            );
        }

        [Test]
        public void A10_AnAddedPairIsLiveOnlyWhenBothWordsAreInTheGrammar()
        {
            var parser = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) },
                new[] { Cmd("match_velocity", P("match", "velocity", "track", "{track}")) },
                soundAlikes: WithPairs(Pair("four", "full"))
            );

            CollectionAssert.DoesNotContain(parser.SoundAlikes.LivePairs, Pair("four", "full"));
        }

        // ---------- A11: the switch off ----------

        [Test]
        public void A11_SwitchedOff_MatchingIsExact()
        {
            var parser = Issue219Parser(VoxrSoundAlikeOptions.Off);

            var results = parser.Parse("range to track one to four four");

            CollectionAssert.IsEmpty(parser.SoundAlikes.LivePairs);
            Assert.IsTrue(
                results.Length == 0 || !results[0].Command.HasSlot("track"),
                "today's exact matcher reads no track from \"one to four four\""
            );
        }

        // ---------- A14: the parser constructor ----------

        [Test]
        public void A14_TheParserConstructorTakesAddedAndSwitchedOffPairs()
        {
            var parser = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) },
                new[]
                {
                    Cmd("query_closure", P("range", "to", "track", "{track}")),
                    Cmd("full_stop", P("full", "stop")),
                },
                soundAlikes: new VoxrSoundAlikeOptions(
                    true,
                    new[] { Pair("four", "full") },
                    new[] { Pair("two", "to") }
                )
            );

            CollectionAssert.Contains(parser.SoundAlikes.LivePairs, Pair("four", "full"));
            CollectionAssert.DoesNotContain(parser.SoundAlikes.LivePairs, Pair("two", "to"));
            CollectionAssert.Contains(
                parser.SoundAlikes.LivePairs,
                Pair("to", "two"),
                "switching off two→to leaves to→two on"
            );

            Assert.AreEqual(
                "one four zero four",
                parser.Parse("range to track one full zero four")[0].Command.GetSlot("track")
            );
            Assert.IsFalse(
                parser.Parse("range to track one to four four")[0].Command.HasSlot("track"),
                "a digit heard as \"to\" no longer reads as two"
            );
            Assert.AreEqual(
                "one two four four",
                parser.Parse("range two track one two four four")[0].Command.GetSlot("track"),
                "the literal \"to\" heard as \"two\" still matches"
            );
        }

        // ---------- A15: bad declarations are reported, not thrown ----------

        static VoxrCommandParser BuildWith(VoxrSoundAlikeOptions options) =>
            new VoxrCommandParser(
                Array.Empty<VoxrSlotDefinition>(),
                new[] { Cmd("cease_fire", P("cease", "fire")) },
                soundAlikes: options
            );

        [TestCase("", "two", "a word is empty")]
        [TestCase("   ", "two", "a word is empty")]
        [TestCase("four", "fu ll", "holds a space")]
        [TestCase("four", "four", "both words are the same")]
        [TestCase("Four", "full", "has uppercase letters")]
        public void A15_AMalformedAddedPair_IsReportedAndIgnored(string written, string heard, string problem)
        {
            LogAssert.Expect(
                LogType.Warning,
                new Regex(
                    $@"Sound-alike pair added \[0\] \(""{Regex.Escape(written)}"" heard as ""{Regex.Escape(heard)}""\) is ignored: .*{problem}"
                )
            );

            VoxrCommandParser parser = null;
            Assert.DoesNotThrow(() => parser = BuildWith(WithPairs(Pair(written, heard))));

            CollectionAssert.DoesNotContain(parser.SoundAlikes.LivePairs, Pair(written, heard));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void A15_SwitchingOffAPairThatIsNotBuiltIn_IsReportedAndIgnored()
        {
            LogAssert.Expect(
                LogType.Warning,
                new Regex(
                    @"Sound-alike built-in pair switched off \[0\] \(""four"" heard as ""full""\) is ignored: it is not a built-in pair"
                )
            );

            Assert.DoesNotThrow(
                () => BuildWith(new VoxrSoundAlikeOptions(true, null, new[] { Pair("four", "full") }))
            );
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void A15_AWellFormedPairBesideABadOne_StillApplies()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"pair added \[0\].*is ignored"));
            LogAssert.Expect(LogType.Log, new Regex("Sound-alike pairs live in this grammar"));

            var parser = new VoxrCommandParser(
                new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) },
                new[]
                {
                    Cmd("match_velocity", P("match", "velocity", "track", "{track}")),
                    Cmd("full_stop", P("full", "stop")),
                },
                soundAlikes: WithPairs(Pair("FOUR", "full"), Pair("four", "full"))
            );

            Assert.AreEqual(
                "one two four four",
                parser.Parse("match velocity track one two full four")[0].Command.GetSlot("track")
            );
        }
    }

    // A9's eager-commit tests: one per structural check the design names. Each grammar puts
    // a word and its sound-alike at the position the check compares, and the switched-off
    // parser shows the verdict the exact matcher gave.
    public class VoxrSoundAlikeEagerTests
    {
        static VoxrCommandDefinition Cmd(string intent, params string[][] patterns) =>
            new VoxrCommandDefinition(intent, patterns);

        static string[] P(params string[] elements) => elements;

        static string[] Tok(string text) => text.Split(' ');

        static EagerCommitVerdict Verdict(VoxrCommandParser parser, string buffer) =>
            parser.TryEagerCommit(Tok(buffer), null, 0.6f, 0.4f);

        static VoxrCommandParser Build(
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            bool on = true
        ) =>
            new VoxrCommandParser(
                slots,
                commands,
                soundAlikes: on ? null : VoxrSoundAlikeOptions.Off
            );

        [Test]
        public void A9_TryEagerCommit_ABufferHoldingASoundAlikeCommitsAsItsExactFormDoes()
        {
            var commands = new[]
            {
                Cmd("mode_weapons", P("switch", "to", "weapons")),
                Cmd("heading", P("heading", "{h}")),
            };
            var parser = Build(
                new[] { VoxrSlotDefinition.NumberSequence("h", minWords: 3, maxWords: 3) },
                commands
            );

            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(parser, "switch to weapons"));
            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(parser, "switch two weapons"));
        }

        [Test]
        public void A9_TerminalCheck_AFixedWidthRunWithASoundAlikeCommitsAsItsExactDigitsDo()
        {
            var parser = Build(
                new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) },
                new[] { Cmd("query_closure", P("range", "to", "track", "{track}")) }
            );

            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(parser, "range to track one two four four"));
            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(parser, "range to track one to four four"));
        }

        [Test]
        public void A9_PatternStartWords_ALeftoverTwoCanStartAPatternWrittenWithTo()
        {
            // cease_fire leaves the last word over, and cease_fire_over_to spans the buffer with
            // one medial miss (0.75). A leftover word that can start a pattern costs cease_fire
            // nothing, so cease_fire wins at 1.0 and the buffer waits for the flush, which can
            // still read the next command from that word. `to base now` cannot be read from one
            // word, so only the start-word set says "two" can begin it. `dial {n}` puts "two" in
            // the grammar without making it a start word of its own.
            var slots = new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 3) };
            var commands = new[]
            {
                Cmd("cease_fire", P("cease", "fire")),
                Cmd("cease_fire_over_to", P("cease", "fire", "over", "to")),
                Cmd("go_to_base", P("to", "base", "now")),
                Cmd("dial", P("dial", "{n}")),
            };
            var parser = Build(slots, commands);

            Assert.AreEqual(
                EagerCommitVerdict.Commit,
                Verdict(parser, "cease fire over two"),
                "cease_fire_over_to commits when it wins"
            );
            Assert.AreEqual(EagerCommitVerdict.None, Verdict(parser, "cease fire to"));
            Assert.AreEqual(
                EagerCommitVerdict.None,
                Verdict(parser, "cease fire two"),
                "the sound-alike form gives the exact form's verdict"
            );
        }

        [Test]
        public void A9_PrefixCheck_ALiteralComparesAsItsSoundAlike()
        {
            // `go two` is a prefix of `go to base` once "two" and "to" match the same heard word.
            var commands = new[] { Cmd("go_two", P("go", "two")), Cmd("go_to_base", P("go", "to", "base")) };

            var on = Build(Array.Empty<VoxrSlotDefinition>(), commands);
            Assert.AreEqual(EagerCommitVerdict.HoldExtendable, Verdict(on, "go two"));
            // "go to" falls back as it stands (exactly, `go to base` wins), so it takes the
            // switch-off verdict: cross-command-sound-alike A10, ruled over A7 on 2026-12-10.
            Assert.AreEqual(EagerCommitVerdict.None, Verdict(on, "go to"));

            var off = Build(Array.Empty<VoxrSlotDefinition>(), commands, on: false);
            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(off, "go two"));
        }

        [Test]
        public void A9_SiblingPrefixCheck_TheSharedLiteralRunReadsThroughASoundAlike()
        {
            // `set to {a}` and `set two {b}` share "set to"/"set two" word for word once the pair
            // is live, and {b} runs wider than {a}: "set to five" may grow into "set two five five".
            var slots = new[]
            {
                VoxrSlotDefinition.NumberSequence("a", minWords: 1, maxWords: 1),
                VoxrSlotDefinition.NumberSequence("b", minWords: 1, maxWords: 2),
            };
            var commands = new[]
            {
                Cmd("set_to", P("set", "to", "{a}")),
                Cmd("set_two", P("set", "two", "{b}")),
            };

            Assert.AreEqual(EagerCommitVerdict.HoldExtendable, Verdict(Build(slots, commands), "set to five"));
            Assert.AreEqual(
                EagerCommitVerdict.Commit,
                Verdict(Build(slots, commands, on: false), "set to five")
            );
        }

        [Test]
        public void A9_SlotStartCheck_ANumberSlotCanStartOnTheWordALiteralIsHeardAs()
        {
            // `call to` heard as "call two" may grow into `call {n} now`. One digit wide, so the
            // slot cannot extend the literal and only the slot-start check can see it.
            var slots = new[] { VoxrSlotDefinition.NumberSequence("n", minWords: 1, maxWords: 1) };
            var commands = new[] { Cmd("call_to", P("call", "to")), Cmd("call_n", P("call", "{n}", "now")) };

            var on = Build(slots, commands);
            Assert.AreEqual(EagerCommitVerdict.HoldExtendable, Verdict(on, "call to"));
            // "call two" falls back as it stands (exactly, `call {n} now` wins), so it takes the
            // switch-off verdict: cross-command-sound-alike A10, ruled over A7 on 2026-12-10.
            Assert.AreEqual(EagerCommitVerdict.None, Verdict(on, "call two"));

            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(Build(slots, commands, on: false), "call to"));
        }

        [Test]
        public void A9_SlotExtensionCheck_ASlotValueCanExtendTheWordALiteralIsHeardAs()
        {
            // `go two` heard as "go to" may grow into `go {place}` with place "to base".
            var slots = new[] { new VoxrSlotDefinition("place", new[] { "to base", "home" }) };
            var commands = new[] { Cmd("go_two", P("go", "two")), Cmd("go_place", P("go", "{place}")) };

            var on = Build(slots, commands);
            Assert.AreEqual(EagerCommitVerdict.HoldExtendable, Verdict(on, "go two"));
            Assert.AreEqual(EagerCommitVerdict.HoldExtendable, Verdict(on, "go to"));

            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(Build(slots, commands, on: false), "go two"));
        }

        [Test]
        public void A19_ThePollPathStaysAllocationFreeThroughALiteralSubstitution()
        {
            // Literal-only, as the other poll-path allocation tests are: a matched slot
            // allocates its own value. "count two" is what puts "two" in the grammar.
            var parser = Build(
                Array.Empty<VoxrSlotDefinition>(),
                new[]
                {
                    Cmd("mode_weapons", P("switch", "to", "weapons")),
                    Cmd("count_two", P("count", "two")),
                }
            );
            var tokens = Tok("switch two weapons");

            Assert.AreEqual(
                EagerCommitVerdict.Commit,
                parser.TryEagerCommit(tokens, null, 0.6f, 0.4f),
                "the substitution is reached, and this call is the warm-up"
            );
            Assert.That(
                () =>
                {
                    for (int i = 0; i < 100; i++)
                        parser.TryEagerCommit(tokens, null, 0.6f, 0.4f);
                },
                Is.Not.AllocatingGCMemory()
            );
        }

        [Test]
        public void A8_TheEagerScanBreaksATwinTieAsTheFlushDoes()
        {
            var parser = Build(
                Array.Empty<VoxrSlotDefinition>(),
                new[]
                {
                    Cmd("time_to_overshoot", P("time", "to", "overshoot")),
                    Cmd("time_two_overshoot", P("time", "two", "overshoot")),
                }
            );

            Assert.AreEqual(EagerCommitVerdict.Commit, Verdict(parser, "time two overshoot"));
            Assert.AreEqual("time_two_overshoot", parser.Parse("time two overshoot")[0].Command.Intent);
        }
    }

    // The recogniser: the switch and the two lists, from code (A14), the rebuild on a
    // command-set switch (A10), and warnings at configure (A15).
    public class VoxrSoundAlikeRecogniserTests
    {
        GameObject _go;
        VoxrCommandRecogniser _recogniser;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("SoundAlikeRecogniser");
            _recogniser = _go.AddComponent<VoxrCommandRecogniser>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                UnityEngine.Object.DestroyImmediate(_go);
        }

        static VoxrSlotDefinition[] Slots() =>
            new[] { VoxrSlotDefinition.NumberSequence("track", minWords: 4, maxWords: 4) };

        static VoxrCommandDefinition[] Commands() =>
            new[]
            {
                new VoxrCommandDefinition("query_closure", new[] { new[] { "range", "to", "track", "{track}" } }),
                new VoxrCommandDefinition("full_stop", new[] { new[] { "full", "stop" } }),
            };

        void Configure()
        {
            _recogniser.Configure(Slots(), Commands());
            _recogniser.BufferWindow = 0f;
            _recogniser.CommandCooldown = 0f;
        }

        string FiredTrack(string text)
        {
            string track = null;
            void OnRecognised(VoxrCommand cmd) => track = cmd.GetSlot("track");
            _recogniser.OnCommandRecognised += OnRecognised;
            _recogniser.InjectText(text);
            _recogniser.OnCommandRecognised -= OnRecognised;
            return track;
        }

        [Test]
        public void A14_OnByDefault_Issue219FiresWithNoConsumerChange()
        {
            Configure();

            Assert.AreEqual("one two four four", FiredTrack("range to track one to four four"));
        }

        [Test]
        public void A14_CodePath_SetsTheSwitchAndBothLists()
        {
            _recogniser.SetSoundAlikeMatching(
                true,
                new[] { new VoxrSoundAlikePair("four", "full") },
                new[] { new VoxrSoundAlikePair("two", "to") }
            );
            Configure();

            Assert.AreEqual("one four zero four", FiredTrack("range to track one full zero four"));
            Assert.IsNull(FiredTrack("range to track one to four four"), "two→to is switched off");
            Assert.AreEqual(
                "one two four four",
                FiredTrack("range two track one two four four"),
                "to→two, the other direction, still matches"
            );
        }

        [Test]
        public void A14_CodePath_TakesEffectOnTheNextParserBuild()
        {
            Configure();
            _recogniser.SetSoundAlikeMatching(false);

            Assert.AreEqual(
                "one two four four",
                FiredTrack("range to track one to four four"),
                "the parser in use was built with the switch on"
            );

            _recogniser.RebuildParser();

            Assert.IsNull(FiredTrack("range to track one to four four"), "the rebuilt parser is exact");
        }

        [Test]
        public void A15_ABadDeclarationWarnsAtConfigure_NotWhenSet()
        {
            _recogniser.SetSoundAlikeMatching(true, new[] { new VoxrSoundAlikePair("four", "four") });
            LogAssert.NoUnexpectedReceived();

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"Sound-alike pair added \[0\] \(""four"" heard as ""four""\) is ignored: both words are the same")
            );
            LogAssert.Expect(LogType.Log, new Regex("Sound-alike pairs live in this grammar"));
            Configure();
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void A10_SwitchingCommandSetsRebuildsTheLiveSet()
        {
            // Only the "too far" set puts "too" in the grammar, so to→too is live only there.
            var withToo = new VoxrCommandSet(
                "with_too",
                new[]
                {
                    new VoxrCommandDefinition("mode_weapons", new[] { new[] { "switch", "to", "weapons" } }),
                    new VoxrCommandDefinition("too_far", new[] { new[] { "too", "far" } }),
                }
            );
            var plain = new VoxrCommandSet(
                "plain",
                new[] { new VoxrCommandDefinition("mode_weapons", new[] { new[] { "switch", "to", "weapons" } }) }
            );
            _recogniser.Configure(Array.Empty<VoxrSlotDefinition>(), new[] { withToo, plain });
            _recogniser.BufferWindow = 0f;
            _recogniser.CommandCooldown = 0f;

            int fired = 0;
            _recogniser.OnCommandRecognised += _ => fired++;

            _recogniser.SetActiveSets("with_too");
            _recogniser.InjectText("switch too weapons");
            Assert.AreEqual(1, fired, "\"too\" is a grammar word while its set is active");
            CollectionAssert.Contains(_recogniser.SoundAlikes.LivePairs, new VoxrSoundAlikePair("to", "too"));

            _recogniser.SetActiveSets("plain");
            _recogniser.InjectText("switch too weapons");
            Assert.AreEqual(1, fired, "with that set off, \"too\" is no grammar word");
            CollectionAssert.IsEmpty(_recogniser.SoundAlikes.LivePairs);

            _recogniser.SetActiveSets("with_too");
            _recogniser.InjectText("switch too weapons");
            Assert.AreEqual(2, fired, "switching back rebuilds it again");
        }
    }
}
