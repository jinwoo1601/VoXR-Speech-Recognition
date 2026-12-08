// ============================================================================
// Purpose:  Tests that the JSON dispatcher tells the bridge's error payload from a result whose word is "error"
// Layer:    Tests.Runtime
// Owns:     VoxrErrorPayloadTests (public class)
// Depends:  VoxrSpeechRecogniser, EditorJsonDispatcher, VoxrBridgeErrorCode
// ============================================================================
#if UNITY_EDITOR_WIN
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace VoXR.Tests.Runtime
{
    public class VoxrErrorPayloadTests
    {
        // libvosk's own layout: a newline after the brace and a space before every colon.
        const string FinalHeardError =
            "{\n  \"result\" : [{\n      \"conf\" : 1.000000,\n      \"end\" : 1.110000,\n"
            + "      \"start\" : 0.870000,\n      \"word\" : \"error\"\n    }],\n  \"text\" : \"error\"\n}";
        const string PartialHeardError = "{\n  \"partial\" : \"error\"\n}";
        const string WordsOnPartialHeardError =
            "{\n  \"partial\" : \"error\",\n  \"partial_result\" : [{\n      \"conf\" : 1.000000,\n"
            + "      \"end\" : 1.110000,\n      \"start\" : 0.870000,\n      \"word\" : \"error\"\n    }]\n}";

        GameObject _go;
        VoxrSpeechRecogniser _speech;
        List<string> _errors;
        List<VoxrBridgeErrorCode> _errorCodes;
        List<VoxrResult> _finals;
        List<string> _partials;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("ErrorPayloadTest");
            _speech = _go.AddComponent<VoxrSpeechRecogniser>();
            _errors = new List<string>();
            _errorCodes = new List<VoxrBridgeErrorCode>();
            _finals = new List<VoxrResult>();
            _partials = new List<string>();
            _speech.OnError += (code, msg) =>
            {
                _errorCodes.Add(code);
                _errors.Add($"{code}: {msg}");
            };
            _speech.OnResult += result => _finals.Add(result);
            _speech.OnPartialResult += text => _partials.Add(text);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        void Dispatch(string json, bool isFinal) =>
            _speech.EditorDispatcher(Encoding.UTF8.GetBytes(json), isFinal);

        [Test]
        public void FinalWhoseWordIsError_ReachesOnResult_AndRaisesNoError()
        {
            Dispatch(FinalHeardError, isFinal: true);

            Assert.IsEmpty(_errors, $"OnError fired: [{string.Join("; ", _errors)}]");
            Assert.AreEqual(1, _finals.Count, "OnResult count");
            Assert.AreEqual("error", _finals[0].Text);
            Assert.AreEqual(1, _finals[0].Words.Length, "word count");
            Assert.AreEqual("error", _finals[0].Words[0].Text);
        }

        [Test]
        public void PartialWhoseTextIsError_ReachesOnPartialResult_AndRaisesNoError()
        {
            Dispatch(PartialHeardError, isFinal: false);

            Assert.IsEmpty(_errors, $"OnError fired: [{string.Join("; ", _errors)}]");
            CollectionAssert.AreEqual(new[] { "error" }, _partials);
        }

        [Test]
        public void WordsOnPartialWhoseWordIsError_ReachesOnPartialResult_AndRaisesNoError()
        {
            Dispatch(WordsOnPartialHeardError, isFinal: false);

            Assert.IsEmpty(_errors, $"OnError fired: [{string.Join("; ", _errors)}]");
            CollectionAssert.AreEqual(new[] { "error" }, _partials);
        }

        // The two payloads NativeBridge~/src/vosk_bridge.cpp queues, both as non-final.
        [TestCase("{\"error\": \"audio device error\", \"code\": 2}", VoxrBridgeErrorCode.AudioDeviceUnavailable)]
        [TestCase("{\"error\": \"ring buffer overflow\", \"code\": 4}", VoxrBridgeErrorCode.RingBufferOverflow)]
        public void BridgeErrorPayload_RaisesOnErrorWithItsCode_AndNoResult(
            string json,
            VoxrBridgeErrorCode expected
        )
        {
            Dispatch(json, isFinal: false);

            CollectionAssert.AreEqual(new[] { expected }, _errorCodes);
            Assert.IsEmpty(_finals, "OnResult fired for an error payload");
            Assert.IsEmpty(_partials, "OnPartialResult fired for an error payload");
        }
    }
}
#endif
