// ============================================================================
// Purpose:  EditMode tests for sound-alike matching's Editor surfaces (requirements A7, A14, A16)
// Layer:    Tests.Editor
// Owns:     VoxrSoundAlikeEditorTests (public class)
// Depends:  VoxrCommandRecogniser, VoxrCommandParser, VoxrDebugWindow, VoxrDebugSessionLog
// ============================================================================
using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VoXR;
using VoXR.Commands;
using VoXR.Editor;

namespace VoXR.Tests.Editor
{
    public class VoxrSoundAlikeEditorTests
    {
        GameObject _go;
        VoxrCommandRecogniser _recogniser;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("SoundAlikeEditorRecogniser");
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

        static void SetPair(SerializedProperty list, int index, string written, string heard)
        {
            var entry = list.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("written").stringValue = written;
            entry.FindPropertyRelative("heard").stringValue = heard;
        }

        // ---------- A14: the inspector path ----------

        [Test]
        public void A14_Inspector_ShowsTheSwitchOnByDefaultAndTwoPairLists()
        {
            using (var serialized = new SerializedObject(_recogniser))
            {
                var on = serialized.FindProperty("soundAlikeMatching");
                Assert.IsNotNull(on, "the switch is a serialized field");
                Assert.AreEqual(SerializedPropertyType.Boolean, on.propertyType);
                Assert.IsTrue(on.boolValue, "on by default");

                foreach (string name in new[] { "soundAlikePairsAdded", "builtInSoundAlikePairsSwitchedOff" })
                {
                    var list = serialized.FindProperty(name);
                    Assert.IsNotNull(list, $"'{name}' is a serialized field");
                    Assert.IsTrue(list.isArray, $"'{name}' is a list");

                    list.arraySize = 1;
                    var entry = list.GetArrayElementAtIndex(0);
                    Assert.IsNotNull(entry.FindPropertyRelative("written"), "each entry names the written word");
                    Assert.IsNotNull(entry.FindPropertyRelative("heard"), "and the heard word");
                }
            }
        }

        [Test]
        public void A14_Inspector_PairsAddedAndSwitchedOffThere_ApplyAtTheNextParserBuild()
        {
            using (var serialized = new SerializedObject(_recogniser))
            {
                var added = serialized.FindProperty("soundAlikePairsAdded");
                added.arraySize = 1;
                SetPair(added, 0, "four", "full");

                var switchedOff = serialized.FindProperty("builtInSoundAlikePairsSwitchedOff");
                switchedOff.arraySize = 1;
                SetPair(switchedOff, 0, "two", "to");

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Configure();

            Assert.AreEqual("one four zero four", FiredTrack("range to track one full zero four"));
            Assert.IsNull(FiredTrack("range to track one to four four"), "two→to is switched off");
            Assert.AreEqual(
                "one two four four",
                FiredTrack("range two track one two four four"),
                "switching off two→to leaves to→two matching"
            );
        }

        [Test]
        public void A14_Inspector_TheSwitchOff_GivesExactMatching()
        {
            using (var serialized = new SerializedObject(_recogniser))
            {
                serialized.FindProperty("soundAlikeMatching").boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Configure();

            Assert.IsNull(FiredTrack("range to track one to four four"));
            Assert.AreEqual("one two four four", FiredTrack("range to track one two four four"));
        }

        // ---------- A7: the per-word list keeps what was heard ----------

        [Test]
        public void A7_TheDiagnosticWordsKeepTheHeardWord()
        {
            Configure();
            var words = VoxrSpeechRecogniser.CreateSimulatedWords("range to track one to four four", 0.9f);

            _recogniser.InjectText("range to track one to four four", words);

            var diag = _recogniser.LastMatchDiagnostics;
            Assert.AreEqual("to", diag.Words[4].Text, "the per-word list holds the heard \"to\"");
            Assert.AreEqual("range to track one to four four", diag.InputText);
            Assert.AreEqual("one two four four", diag.Attempts[0].Slots[0].Value, "the value holds its digit");
            Assert.AreEqual(3, diag.Attempts[0].Slots[0].StartWord);
            Assert.AreEqual(7, diag.Attempts[0].Slots[0].EndWord, "spanning the heard words");
        }

        // ---------- A16: the live set, the twin note, the substitution record ----------

        [Test]
        public void A16_TheValidationOutputListsTheLivePairsAsInformation()
        {
            LogAssert.Expect(
                LogType.Log,
                new Regex(@"\[VoxrCommandParser\] Sound-alike pairs live in this grammar \(written→heard\): two→to, to→two\.")
            );

            new VoxrCommandParser(Slots(), Commands());

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void A16_TheValidationOutputIsSilentWhenNoPairIsLive()
        {
            new VoxrCommandParser(
                Array.Empty<VoxrSlotDefinition>(),
                new[] { new VoxrCommandDefinition("cease_fire", new[] { new[] { "cease", "fire" } }) }
            );

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void A16_TheValidationOutputNotesARedundantTwinAsInformation()
        {
            LogAssert.Expect(LogType.Log, new Regex("Sound-alike pairs live in this grammar"));
            LogAssert.Expect(
                LogType.Log,
                new Regex(
                    @"Command 'query_closure': pattern 1 ""range two track \{track\}"" differs from pattern 0 "
                        + @"""range to track \{track\}"" only by live sound-alike pairs \(to→two\)"
                )
            );

            new VoxrCommandParser(
                Slots(),
                new[]
                {
                    new VoxrCommandDefinition(
                        "query_closure",
                        new[]
                        {
                            new[] { "range", "to", "track", "{track}" },
                            new[] { "range", "two", "track", "{track}" },
                        }
                    ),
                }
            );

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void A16_TheCommandDebugWindowShowsTheLiveSet()
        {
            Configure();

            Assert.AreEqual(
                "Sound-alikes: two→to, to→two",
                VoxrDebugWindow.SoundAlikeLine(_recogniser.SoundAlikes)
            );

            _recogniser.SetSoundAlikeMatching(false);
            _recogniser.RebuildParser();

            Assert.AreEqual("Sound-alikes: off", VoxrDebugWindow.SoundAlikeLine(_recogniser.SoundAlikes));
        }

        [Test]
        public void A16_TheSessionLogRecordsEachSubstitutionOnItsAttempt()
        {
            Configure();

            _recogniser.InjectText("range two track one to four four");

            var entry = VoxrDebugSessionLog.BuildEntry(_recogniser, _recogniser.LastMatchDiagnostics);
            var substitutions = entry.attempts[0].substitutions;

            Assert.AreEqual(2, substitutions.Length);
            Assert.AreEqual("two", substitutions[0].heard, "the literal \"to\" was heard as \"two\"");
            Assert.AreEqual("to", substitutions[0].written);
            Assert.AreEqual(1, substitutions[0].position);
            Assert.AreEqual("to", substitutions[1].heard, "the digit two was heard as \"to\"");
            Assert.AreEqual("two", substitutions[1].written);
            Assert.AreEqual(4, substitutions[1].position);
        }

        [Test]
        public void A16_AnExactMatchRecordsNoSubstitution()
        {
            Configure();

            _recogniser.InjectText("range to track one two four four");

            var entry = VoxrDebugSessionLog.BuildEntry(_recogniser, _recogniser.LastMatchDiagnostics);
            CollectionAssert.IsEmpty(entry.attempts[0].substitutions);
        }
    }
}
