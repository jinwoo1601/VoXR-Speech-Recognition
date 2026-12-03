using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VoXR;
using VoXR.Commands;

namespace VoXR.Tests.Runtime
{
    // Issue #207: a non-empty partial after the buffer's last final is speech in progress, and
    // the buffer waits for its final instead of flushing on its timer. These run the real Update
    // on the real clock, so each wait leaves a margin of at least 0.15 s either side of the
    // boundary it straddles. The edges that need no clock are PartialHoldsEditorTests.
    public class PartialHoldsTests
    {
        GameObject _go;
        VoxrSpeechRecogniser _speech;
        VoxrCommandRecogniser _recogniser;
        List<VoxrCommand> _fires;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("PartialHolds");
            _speech = _go.AddComponent<VoxrSpeechRecogniser>();
            _recogniser = _go.AddComponent<VoxrCommandRecogniser>();
            _recogniser.SpeechRecogniser = _speech;
            _recogniser.Configure(Slots(), Commands());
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

        static VoxrSlotDefinition[] Slots() => new[]
        {
            new VoxrSlotDefinition("target", new[] { "hotel one", "hotel two" }),
        };

        static VoxrCommandDefinition[] Commands() => new[]
        {
            new VoxrCommandDefinition("status", new[] { new[] { "status" } }),
            new VoxrCommandDefinition("status_report",
                new[] { new[] { "status", "report", "{target}" } }),
            new VoxrCommandDefinition("cease_fire", new[] { new[] { "cease", "fire" } }),
        };

        [UnityTest]
        public IEnumerator PartialHolds_HeldTail_FiresTheLongerCommandNotTheHead()
        {
            _recogniser.BufferWindow = 1.0f;
            _recogniser.EagerFlushOnCompleteMatch = true;
            _recogniser.PrefixHoldSeconds = 0.2f;

            _speech.InjectResult("status");
            _speech.InjectPartialResult("report");
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(0, _fires.Count, "the head must not fire alone while the tail is being spoken");

            _speech.InjectResult("report hotel one");
            yield return new WaitForSeconds(1.2f);

            Assert.AreEqual(1, _fires.Count, "exactly one command fires");
            Assert.AreEqual("status_report", _fires[0].Intent);
            Assert.AreEqual("hotel one", _fires[0].GetSlot("target"));
        }

        [UnityTest]
        public IEnumerator PartialHolds_WindowTail_IsNotLost()
        {
            _recogniser.BufferWindow = 0.5f;

            _speech.InjectResult("cease");
            yield return new WaitForSeconds(0.3f);
            _speech.InjectPartialResult("fire");
            yield return new WaitForSeconds(0.35f);

            Assert.AreEqual(0, _fires.Count, "the window must not close on a tail already being spoken");

            _speech.InjectResult("fire");
            yield return new WaitForSeconds(0.8f);

            Assert.AreEqual(1, _fires.Count, "the head and its tail fire as one command");
            Assert.AreEqual("cease_fire", _fires[0].Intent);
        }

        [UnityTest]
        public IEnumerator PartialHolds_PartialWithEmptyBuffer_StartsNothing()
        {
            _recogniser.BufferWindow = 0.3f;
            var unrecognised = new List<string>();
            _recogniser.OnUnrecognisedSpeech += t => unrecognised.Add(t);

            _speech.InjectPartialResult("cease fire");
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(0, _fires.Count, "a partial alone fires nothing");
            Assert.AreEqual(0, unrecognised.Count, "a partial alone flushes nothing");

            _speech.InjectResult("cease fire");
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(1, _fires.Count, "the next final buffers and flushes on its own window");
        }

        [UnityTest]
        public IEnumerator PartialHolds_SwappedRecogniser_OldPartialHasNoEffect()
        {
            _recogniser.BufferWindow = 0.5f;
            var other = new GameObject("PartialHoldsOther");
            try
            {
                var replacement = other.AddComponent<VoxrSpeechRecogniser>();
                _recogniser.SpeechRecogniser = replacement;

                replacement.InjectResult("cease fire");
                yield return new WaitForSeconds(0.3f);
                _speech.InjectPartialResult("status");
                yield return new WaitForSeconds(0.35f);

                Assert.AreEqual(1, _fires.Count, "a partial on the swapped-out recogniser must not hold the buffer");
                Assert.IsNull(_recogniser.LastPartialResult, "the swapped-out recogniser is unsubscribed");
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void PartialHolds_DisabledComponent_OldPartialHasNoEffect()
        {
            _speech.InjectPartialResult("before");
            _recogniser.enabled = false;

            _speech.InjectPartialResult("after");

            Assert.AreEqual("before", _recogniser.LastPartialResult, "a disabled recogniser hears no partial");
        }
    }
}
