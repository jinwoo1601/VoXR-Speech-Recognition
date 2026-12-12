// ============================================================================
// Purpose:  On-device probe for the r5-tap Quest check (A13): arms the bridge's
//           tap during a live recognition session for a fixed span and writes
//           the drained audio and a JSON record under persistentDataPath
// Layer:    Assets.VoxrTapProbe (host copy; not part of the package)
// Owns:     VoxrTapProbe (MonoBehaviour)
// Depends:  VoxrSpeechRecogniser, BridgeNative (internal, via InternalsVisibleTo)
// ============================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VoXR;
#if UNITY_ANDROID && !UNITY_EDITOR
using VoXR.Native;
#endif

[RequireComponent(typeof(VoxrSpeechRecogniser))]
public class VoxrTapProbe : MonoBehaviour
{
    const string Prefix = "[TapProbe]";
    const string OutDirName = "voxr-tap-probe";
    const int SampleRate = 48000;
    const float SpanSeconds = 20f;
    const float WarmupSeconds = 1f;
    const float StartTimeoutSeconds = 60f;

    [Serializable]
    class Final
    {
        public float atSeconds;
        public string text;
    }

    [Serializable]
    class Record
    {
        public string outcome;
        public int sampleRate = SampleRate;
        public float spanSeconds = SpanSeconds;
        public float armedSeconds;
        public int sampleCount;
        public float samplesPerSecond;
        public bool tapOverflowed;
        public bool ringOverflowed;
        public List<Final> finals = new List<Final>();
        public string wavFile;
        public string deviceModel;
        public string startedUtc;
    }

    VoxrSpeechRecogniser _recogniser;
    readonly float[] _drainBuffer = new float[8192];
    readonly List<float> _samples = new List<float>(SampleRate * (int)(SpanSeconds + 5f));
    readonly Record _record = new Record();
    bool _armed;
    float _armedAt;

    void Awake()
    {
        _recogniser = GetComponent<VoxrSpeechRecogniser>();
        _recogniser.OnFinalResult += OnFinal;
    }

    void OnDestroy()
    {
        if (_recogniser != null)
            _recogniser.OnFinalResult -= OnFinal;
    }

    IEnumerator Start()
    {
        _record.deviceModel = SystemInfo.deviceModel;
        _record.startedUtc = DateTime.UtcNow.ToString("o");
        Log($"persistentDataPath={Application.persistentDataPath}");

#if UNITY_ANDROID && !UNITY_EDITOR
        _recogniser.StartRecognition();
        float deadline = Time.realtimeSinceStartup + StartTimeoutSeconds;
        while (!_recogniser.IsRecognising && Time.realtimeSinceStartup < deadline)
            yield return null;
        if (!_recogniser.IsRecognising)
        {
            Finish("recognition did not start within the timeout");
            yield break;
        }

        yield return new WaitForSecondsRealtime(WarmupSeconds);

        if (BridgeNative.vosk_bridge_tap_arm() != 0)
        {
            Finish("vosk_bridge_tap_arm failed");
            yield break;
        }
        _armed = true;
        _armedAt = Time.realtimeSinceStartup;
        Log($"ARMED for {SpanSeconds} s: speak now");

        while (Time.realtimeSinceStartup - _armedAt < SpanSeconds)
        {
            Drain();
            yield return null;
        }

        BridgeNative.vosk_bridge_tap_disarm();
        _record.armedSeconds = Time.realtimeSinceStartup - _armedAt;
        _armed = false;
        Drain();
        _record.tapOverflowed = BridgeNative.vosk_bridge_tap_overflowed() != 0;
        _record.ringOverflowed = BridgeNative.vosk_bridge_tap_ring_overflowed() != 0;
        Log("DISARMED");
        Finish("done");
#else
        Log("runs on an Android device only; nothing to do in the Editor");
        yield break;
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    void Drain()
    {
        int n;
        while ((n = BridgeNative.vosk_bridge_tap_drain(_drainBuffer, _drainBuffer.Length)) > 0)
            for (int i = 0; i < n; i++)
                _samples.Add(_drainBuffer[i]);
    }
#endif

    void OnFinal(string text)
    {
        if (!_armed)
            return;
        _record.finals.Add(new Final { atSeconds = Time.realtimeSinceStartup - _armedAt, text = text });
    }

    void Finish(string outcome)
    {
        _record.outcome = outcome;
        _record.sampleCount = _samples.Count;
        _record.samplesPerSecond = _record.armedSeconds > 0f ? _samples.Count / _record.armedSeconds : 0f;

        string dir = Path.Combine(Application.persistentDataPath, OutDirName);
        Directory.CreateDirectory(dir);
        string stem = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        if (_samples.Count > 0)
        {
            _record.wavFile = stem + ".wav";
            WriteFloatWav(Path.Combine(dir, _record.wavFile), _samples);
        }
        string jsonPath = Path.Combine(dir, stem + ".json");
        File.WriteAllText(jsonPath, JsonUtility.ToJson(_record, true));

        Log($"outcome={outcome} samples={_record.sampleCount} armedSeconds={_record.armedSeconds:F3} "
            + $"samplesPerSecond={_record.samplesPerSecond:F1} tapOverflowed={_record.tapOverflowed} "
            + $"ringOverflowed={_record.ringOverflowed} finals={_record.finals.Count}");
        Log($"DONE wrote {jsonPath}");
    }

    // 32-bit IEEE float, mono, 48 kHz: the drained samples exactly, no quantisation.
    static void WriteFloatWav(string path, List<float> samples)
    {
        int dataBytes = samples.Count * 4;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(4 + (8 + 18) + (8 + 4) + (8 + dataBytes));
            w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' });
            w.Write(18);
            w.Write((short)3);
            w.Write((short)1);
            w.Write(SampleRate);
            w.Write(SampleRate * 4);
            w.Write((short)4);
            w.Write((short)32);
            w.Write((short)0);
            w.Write(new[] { 'f', 'a', 'c', 't' });
            w.Write(4);
            w.Write(samples.Count);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(dataBytes);
            foreach (float s in samples)
                w.Write(s);
        }
    }

    static void Log(string message) => Debug.Log($"{Prefix} {message}");
}
