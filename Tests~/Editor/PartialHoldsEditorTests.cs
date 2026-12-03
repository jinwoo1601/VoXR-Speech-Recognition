using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VoXR;
using VoXR.Commands;

namespace VoXR.Tests.Editor
{
    // Issue #207's edges that need no clock: speech in progress never delays an explicit flush,
    // an unbuffered recogniser ignores partials, and the Editor diagnostic still records them.
    // The timed rule itself is PartialHoldsTests, in Play Mode.
    public class PartialHoldsEditorTests
    {
        GameObject _go;
        VoxrSpeechRecogniser _speech;
        VoxrCommandRecogniser _recogniser;
        List<VoxrCommand> _fires;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("PartialHoldsEditor");
            _speech = _go.AddComponent<VoxrSpeechRecogniser>();
            _recogniser = _go.AddComponent<VoxrCommandRecogniser>();
            _recogniser.SpeechRecogniser = _speech;
            _recogniser.Configure(
                new[] { new VoxrSlotDefinition("target", new[] { "hotel one", "hotel two" }) },
                new[]
                {
                    new VoxrCommandDefinition("status", new[] { new[] { "status" } }),
                    new VoxrCommandDefinition("cease_fire", new[] { new[] { "cease", "fire" } }),
                });
            _recogniser.CommandCooldown = 0f;
            _fires = new List<VoxrCommand>();
            _recogniser.OnCommandRecognised += c => _fires.Add(c);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        [Test]
        public void PartialHolds_FlushPendingBuffer_WithSpeechInProgress_FlushesAtOnce()
        {
            _recogniser.BufferWindow = 2.0f;

            _speech.InjectResult("cease fire");
            _speech.InjectPartialResult("status");
            _recogniser.FlushPendingBuffer();

            Assert.AreEqual(1, _fires.Count, "push-to-talk release flushes now, speech in progress or not");
            Assert.AreEqual("cease_fire", _fires[0].Intent);
        }

        [Test]
        public void PartialHolds_ZeroBufferWindow_IgnoresPartials()
        {
            _recogniser.BufferWindow = 0f;

            _speech.InjectResult("cease");
            _speech.InjectPartialResult("fire");
            _speech.InjectResult("fire");

            Assert.AreEqual(0, _fires.Count, "with no buffer each final stands alone, partials or not");
        }

        [Test]
        public void PartialHolds_LastPartialResult_RecordsTheLastPartial()
        {
            _recogniser.BufferWindow = 2.0f;
            _speech.InjectResult("status");

            _speech.InjectPartialResult("report");
            _speech.InjectPartialResult("report hotel");

            Assert.AreEqual("report hotel", _recogniser.LastPartialResult);
        }
    }
}
