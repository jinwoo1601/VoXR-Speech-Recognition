// ============================================================================
// Purpose:  EditMode tests for the cross-command sound-alike fallback record (cross-command-sound-alike requirement A15)
// Layer:    Tests.Editor
// Owns:     VoxrCrossCommandSoundAlikeEditorTests (public class)
// Depends:  VoxrCommandRecogniser, VoxrDebugSessionLog, VoxrDebugWindow
// ============================================================================
using NUnit.Framework;
using UnityEngine;
using VoXR.Commands;
using VoXR.Editor;

namespace VoXR.Tests.Editor
{
    public class VoxrCrossCommandSoundAlikeEditorTests
    {
        GameObject _go;
        VoxrCommandRecogniser _recogniser;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("CrossCommandSoundAlikeEditorRecogniser");
            _recogniser = _go.AddComponent<VoxrCommandRecogniser>();
            _recogniser.Configure(
                new[] { VoxrSlotDefinition.NumberSequence("heading", minWords: 3, maxWords: 3) },
                new[]
                {
                    new VoxrCommandDefinition("set_heading", new[] { new[] { "set", "heading", "{heading}" } }),
                    new VoxrCommandDefinition("to_base_now", new[] { new[] { "to", "base", "now" } }),
                }
            );
            _recogniser.BufferWindow = 0f;
            _recogniser.CommandCooldown = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        [Test]
        public void A15_TheSessionLogEntryCarriesTheFallbackWithBothCounts()
        {
            _recogniser.InjectText("set heading one two to base now");

            var entry = VoxrDebugSessionLog.BuildEntry(_recogniser, _recogniser.LastMatchDiagnostics);

            // Through pairs set_heading reads "one two two" at 0.6 and to_base_now is lost;
            // exactly, set_heading falls below minScore and to_base_now clears it.
            Assert.AreEqual(2, entry.soundAlikeFallback.Length);
            Assert.AreEqual("set_heading", entry.soundAlikeFallback[0].intent);
            Assert.AreEqual(1, entry.soundAlikeFallback[0].countThroughPairs);
            Assert.AreEqual(0, entry.soundAlikeFallback[0].countExact);
            Assert.AreEqual("to_base_now", entry.soundAlikeFallback[1].intent);
            Assert.AreEqual(0, entry.soundAlikeFallback[1].countThroughPairs);
            Assert.AreEqual(1, entry.soundAlikeFallback[1].countExact);

            Assert.AreEqual(2, entry.attempts.Length, "the kept extraction's two rounds");
            Assert.AreEqual("set_heading", entry.attempts[0].intent);
            Assert.AreEqual("to_base_now", entry.attempts[1].intent);
            Assert.IsTrue(entry.attempts[1].accepted);
            foreach (var attempt in entry.attempts)
                CollectionAssert.IsEmpty(attempt.substitutions, "the exact extraction takes no pair");

            StringAssert.Contains("\"soundAlikeFallback\"", JsonUtility.ToJson(entry));
        }

        [Test]
        public void A15_WithoutAFallback_TheEntryCarriesNoRecord()
        {
            _recogniser.InjectText("set heading one two to");

            var entry = VoxrDebugSessionLog.BuildEntry(_recogniser, _recogniser.LastMatchDiagnostics);

            Assert.AreEqual("one two two", entry.attempts[0].slots[0].value, "the extraction through pairs");
            CollectionAssert.IsEmpty(entry.soundAlikeFallback);
        }

        [Test]
        public void A15_TheCommandDebugWindowShowsTheFallbackAndTheIntents()
        {
            _recogniser.InjectText("set heading one two to base now");

            CollectionAssert.AreEqual(
                new[]
                {
                    "Sound-alike fallback: kept the exact extraction",
                    "  set_heading: 1 through pairs, 0 exact",
                    "  to_base_now: 0 through pairs, 1 exact",
                },
                VoxrDebugWindow.SoundAlikeFallbackLines(_recogniser.LastMatchDiagnostics.SoundAlikeFallback)
            );

            _recogniser.InjectText("set heading one two to");

            CollectionAssert.IsEmpty(
                VoxrDebugWindow.SoundAlikeFallbackLines(_recogniser.LastMatchDiagnostics.SoundAlikeFallback)
            );
        }
    }
}
