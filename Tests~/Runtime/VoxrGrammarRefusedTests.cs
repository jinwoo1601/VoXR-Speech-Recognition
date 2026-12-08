// ============================================================================
// Purpose:  PlayMode tests that a grammar libvosk refuses leaves the Editor backend on its old grammar
// Layer:    Tests.Runtime
// Owns:     VoxrGrammarRefusedTests (public class), FinalJson (nested class)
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
    public class VoxrGrammarRefusedTests
    {
        const string Fixture = "audio/tts/split_close_distance_safe_range_target_hotel_one.wav";

        // Narrow enough that the fixture decodes differently under it than in free dictation.
        const string KeptGrammar = "[\"hotel one\", \"[unk]\"]";

        // VoxrGrammarValidator refuses it, so the test calls the backend directly to reach
        // libvosk 0.3.45, whose vosk_recognizer_new_grm returns NULL for it.
        const string RefusedGrammar = "[1,2]";

        [System.Serializable]
        class FinalJson
        {
            public string text;
        }

        GameObject _go;
        VoxrSpeechRecogniser _speech;
        List<string> _errors;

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
            _go = new GameObject("GrammarRefusedTest");
            _speech = _go.AddComponent<VoxrSpeechRecogniser>();
            _errors = new List<string>();
            _speech.OnError += (code, msg) => _errors.Add($"{code}: {msg}");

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

        IEnumerator Replay(List<string> finals)
        {
            float[] samples = VoxrWavReader.ReadFile(FixturePath);
            var backend = _speech.EditorBackend;
            Assert.IsTrue(
                backend.StartPlayback(samples, 48000, (c, m) => _errors.Add(m)),
                $"StartPlayback refused: [{string.Join("; ", _errors)}]"
            );

            EditorJsonDispatcher dispatch = (json, isFinal) =>
            {
                if (isFinal)
                {
                    string text = JsonUtility.FromJson<FinalJson>(Encoding.UTF8.GetString(json)).text;
                    if (text.Length > 0)
                        finals.Add(text);
                }
            };

            int guard = 0;
            while (backend.TickPlayback(dispatch))
            {
                Assert.Less(++guard, 10000, "playback did not complete");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator RefusedGrammar_KeepsTheOldGrammar_AndTheBackendStillDecodes()
        {
            var backend = _speech.EditorBackend;
            var free = new List<string>();
            yield return Replay(free);

            _speech.SetGrammar(KeptGrammar);
            Assert.IsEmpty(_errors, $"SetGrammar raised: [{string.Join("; ", _errors)}]");
            var before = new List<string>();
            yield return Replay(before);
            CollectionAssert.AreNotEqual(free, before, "the kept grammar must change the decode");

            var refusal = new List<VoxrBridgeErrorCode>();
            backend.SetGrammar(RefusedGrammar, (code, msg) => refusal.Add(code));
            CollectionAssert.AreEqual(new[] { VoxrBridgeErrorCode.ModelLoadFailed }, refusal);

            backend.Reset();
            var after = new List<string>();
            yield return Replay(after);

            CollectionAssert.AreEqual(before, after, $"free dictation: [{string.Join(" | ", free)}]");
            Assert.IsEmpty(_errors, $"the replays raised: [{string.Join("; ", _errors)}]");
        }
    }
}
#endif
