// ============================================================================
// Purpose:  PlayMode tests of the Editor backend's internal partial-words switch on a replayed fixture
// Layer:    Tests.Runtime
// Owns:     VoxrPartialWordsTests (public class), PartialJson (nested class), PartialWord (nested class)
// Depends:  VoxrSpeechRecogniser, EditorMicBackend, EditorJsonDispatcher, VoxrWavReader
// ============================================================================
#if UNITY_EDITOR_WIN
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VoXR.Testing;

namespace VoXR.Tests.Runtime
{
    public class VoxrPartialWordsTests
    {
        // Words on, this clip's partial text repeats while its word confs and times
        // move, so a dedupe on the whole json would deliver the same text twice.
        const string Fixture = "audio/tts/split_close_distance_safe_range_target_hotel_one.wav";
        const string FixtureGrammar = "[\"close distance safe range target hotel one\"]";

        [System.Serializable]
        class PartialJson
        {
            public string partial;
            public PartialWord[] partial_result;
        }

        [System.Serializable]
        class PartialWord
        {
            public string word;
        }

        GameObject _go;
        VoxrSpeechRecogniser _speech;
        List<string> _errors;
        List<string> _heard;

        static string FixturePath
        {
            get
            {
                var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(
                    typeof(VoxrSpeechRecogniser).Assembly
                );
                Assert.IsNotNull(pkg, "PackageInfo not found for the VoXR runtime assembly");
                return Path.Combine(
                    pkg.resolvedPath,
                    "Tests",
                    "Fixtures",
                    Fixture.Replace('/', Path.DirectorySeparatorChar)
                );
            }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _go = new GameObject("PartialWordsTest");
            _speech = _go.AddComponent<VoxrSpeechRecogniser>();
            _errors = new List<string>();
            _heard = new List<string>();
            _speech.OnError += (code, msg) => _errors.Add($"{code}: {msg}");
            _speech.OnPartialResult += text => _heard.Add(text);

            var init = _speech.InitialiseAsync();
            while (!init.IsCompleted)
                yield return null;

            Assert.IsTrue(
                _speech.IsInitialised,
                "Recogniser failed to initialise — is the VOSK model available to the "
                    + $"host project? Errors: [{string.Join("; ", _errors)}]"
            );
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _speech.EditorBackend?.StopPlayback();
            Object.Destroy(_go);
            yield return null;
        }

        IEnumerator Replay(List<string> partials)
        {
            float[] samples = VoxrWavReader.ReadFile(FixturePath);
            var backend = _speech.EditorBackend;
            Assert.IsTrue(
                backend.StartPlayback(samples, 48000, (c, m) => _errors.Add(m)),
                $"StartPlayback refused: [{string.Join("; ", _errors)}]"
            );

            EditorJsonDispatcher dispatch = (json, isFinal) =>
            {
                if (!isFinal)
                    partials.Add(Encoding.UTF8.GetString(json));
                _speech.EditorDispatcher(json, isFinal);
            };

            int guard = 0;
            while (backend.TickPlayback(dispatch))
            {
                Assert.Less(++guard, 10000, "playback did not complete");
                yield return null;
            }
        }

        static PartialJson Parse(string json) => JsonUtility.FromJson<PartialJson>(json);

        static List<string> Texts(List<string> partials) => partials.ConvertAll(json => Parse(json).partial);

        static void AssertNoneCarryPartialResult(List<string> partials)
        {
            Assert.IsTrue(
                Texts(partials).Exists(text => text.Length > 0),
                $"the replay delivered no non-empty partial: [{string.Join(" | ", partials)}]"
            );
            foreach (string json in partials)
                StringAssert.DoesNotContain("\"partial_result\"", json);
        }

        static void AssertEachNonEmptyCarriesItsWords(List<string> partials)
        {
            List<string> nonEmpty = partials.FindAll(json => Parse(json).partial.Length > 0);
            Assert.IsNotEmpty(
                nonEmpty,
                $"the words-on replay delivered no non-empty partial: [{string.Join(" | ", partials)}]"
            );
            foreach (string json in nonEmpty)
            {
                PartialJson parsed = Parse(json);
                StringAssert.Contains("\"partial_result\"", json);
                Assert.AreEqual(
                    parsed.partial,
                    string.Join(" ", System.Array.ConvertAll(parsed.partial_result, w => w.word)),
                    json
                );
            }
        }

        [UnityTest]
        public IEnumerator PartialWords_DefaultIsOff_PartialsCarryNoPartialResult()
        {
            Assert.IsFalse(_speech.EditorBackend.PartialWords);

            var partials = new List<string>();
            yield return Replay(partials);

            AssertNoneCarryPartialResult(partials);
        }

        [UnityTest]
        public IEnumerator PartialWordsTurnedOff_PartialsCarryNoPartialResult()
        {
            _speech.EditorBackend.PartialWords = true;
            _speech.EditorBackend.PartialWords = false;

            var partials = new List<string>();
            yield return Replay(partials);

            AssertNoneCarryPartialResult(partials);
        }

        [UnityTest]
        public IEnumerator PartialWordsOff_EmptyFirstPartialIsDeliveredEvenAfterAnEmptyLastOne()
        {
            var first = new List<string>();
            yield return Replay(first);
            var second = new List<string>();
            yield return Replay(second);

            List<string> firstTexts = Texts(first);
            List<string> secondTexts = Texts(second);
            string context = $"first: [{string.Join(" | ", firstTexts)}]; second: [{string.Join(" | ", secondTexts)}]";
            Assert.AreEqual("", firstTexts[0], $"first replay's first partial; {context}");
            Assert.AreEqual("", firstTexts[firstTexts.Count - 1], $"first replay's last partial; {context}");
            Assert.AreEqual("", secondTexts[0], $"second replay's first partial; {context}");
        }

        [UnityTest]
        public IEnumerator PartialWordsOn_EachNonEmptyPartialCarriesWordsJoiningToItsText()
        {
            _speech.EditorBackend.PartialWords = true;

            var partials = new List<string>();
            yield return Replay(partials);

            AssertEachNonEmptyCarriesItsWords(partials);
        }

        [UnityTest]
        public IEnumerator PartialWordsOn_NoTwoConsecutivePartialsShareAText()
        {
            _speech.EditorBackend.PartialWords = true;

            var partials = new List<string>();
            yield return Replay(partials);

            List<string> texts = Texts(partials);
            string context = $"[{string.Join(" | ", texts)}]";
            Assert.GreaterOrEqual(texts.Count, 2, $"the words-on replay delivered too few partials: {context}");
            for (int i = 1; i < texts.Count; i++)
                Assert.AreNotEqual(texts[i - 1], texts[i], $"partials {i - 1} and {i}: {context}");
        }

        [UnityTest]
        public IEnumerator PartialWordsOn_OnPartialResultTextsEqualDeliveredTexts()
        {
            _speech.EditorBackend.PartialWords = true;

            var partials = new List<string>();
            yield return Replay(partials);

            List<string> delivered = Texts(partials);
            Assert.IsTrue(
                delivered.Exists(text => text.Length > 0),
                $"the words-on replay delivered no non-empty partial: [{string.Join(" | ", delivered)}]"
            );
            CollectionAssert.AreEqual(delivered, _heard);
        }

        [UnityTest]
        public IEnumerator PartialWordsOn_AfterSetGrammar_PartialsStillCarryTheirWords()
        {
            _speech.EditorBackend.PartialWords = true;
            _speech.SetGrammar(FixtureGrammar);
            Assert.IsEmpty(_errors, $"SetGrammar raised: [{string.Join("; ", _errors)}]");

            var partials = new List<string>();
            yield return Replay(partials);

            AssertEachNonEmptyCarriesItsWords(partials);
        }
    }
}
#endif
