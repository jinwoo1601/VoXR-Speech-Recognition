// ============================================================================
// Purpose:  The bench's voice verbs: voice, which names the ids, surveys the voice cache before any write and delivers <out>/voice/ (the copies, pin.json, manifest.json, voices.json), and voice-check, its known-value toys
// Layer:    Planning.AbRig
// Owns:     BenchVoices (internal static class)
// Depends:  Bench, JoinedInput
// ============================================================================
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Source = (AbRig.JoinedInput.ManifestCase C, System.Text.Json.JsonElement Raw);
using Surveyed = (
    System.Collections.Generic.List<(string Id, System.Text.Json.JsonElement Record)> Present,
    System.Collections.Generic.List<(string Id, string Reason)> Missing,
    string Status
);

namespace AbRig
{
    static class BenchVoices
    {
        static readonly string[] Ids =
        {
            "af_heart",
            "af_bella",
            "af_nicole",
            "af_sarah",
            "bf_emma",
            "bf_isabella",
            "am_michael",
            "am_fenrir",
            "am_puck",
            "bm_george",
            "bm_fable",
            "bm_lewis",
        };
        static readonly string[] RecordKeys =
        {
            "id",
            "licence",
            "licenceSource",
            "engine",
            "kokoroVersion",
            "misakiVersion",
            "modelSha256",
            "voicePackSha256",
        };
        static readonly string[] NullableKeys = { "kokoroVersion", "misakiVersion", "voicePackSha256" };
        static readonly string[] TextKeys = { "phrase", "segments", "gapSeconds", "peak" };
        const string Baseline = "voices: baseline only — Kokoro not provisioned";
        const double PeakMin = 0.04;
        const double PeakMax = 0.4;
        const int Rate = 48000;

        static List<string> Pick(string spec)
        {
            if (spec == "all")
                return new List<string>(Ids);
            var named = new List<string>();
            foreach (string x in spec.Split(','))
            {
                if (Array.IndexOf(Ids, x) < 0)
                    throw new JoinedInput.Stop(
                        2,
                        "voices: unknown voice \"" + x + "\": valid: " + string.Join(", ", Ids)
                    );
                if (named.Contains(x))
                    throw new JoinedInput.Stop(2, "voices: voice \"" + x + "\" named twice");
                named.Add(x);
            }
            var picked = new List<string>();
            foreach (string id in Ids)
                if (named.Contains(id))
                    picked.Add(id);
            return picked;
        }

        static void OutCheck(string outDir)
        {
            if (
                Array.IndexOf(Path.GetFullPath(outDir).Split('/', '\\'), ".scratch") < 0
                || Array.IndexOf(outDir.Split('/', '\\'), "..") >= 0
            )
                throw new JoinedInput.Stop(
                    2,
                    "voices: --out must lie under .scratch/ (the voiced audio is written there): "
                        + outDir
                );
        }

        static void Fresh(string outDir)
        {
            if (Path.Exists(outDir + "/voice"))
                throw new JoinedInput.Stop(
                    2,
                    "voices: " + outDir + "/voice exists: empty it first"
                );
        }

        static List<Source> Set(string manifestPath, string negativesPath)
        {
            var set = new List<Source>();
            void Add(string path, bool all)
            {
                JoinedInput.Manifest m = JoinedInput.ReadManifest(path);
                JsonElement root = JoinedInput.ParseObject(
                    File.ReadAllText(path, JoinedInput.StrictUtf8),
                    path
                );
                int i = 0;
                foreach (JsonElement raw in root.GetProperty("cases").EnumerateArray())
                {
                    JoinedInput.ManifestCase c = m.Cases[i++];
                    bool spoken =
                        !string.IsNullOrEmpty(c.Phrase)
                        || (c.Segments != null && c.Segments.Length > 0);
                    if (all || (c.Category != "pause-lead" && c.Category != "ladder" && spoken))
                        set.Add((c, raw));
                }
            }
            Add(manifestPath, false);
            Add(negativesPath, true);
            return set;
        }

        static string Stem(JoinedInput.ManifestCase c) => Path.GetFileNameWithoutExtension(c.Name);

        static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();

        static string RenderId(JsonElement record)
        {
            var digests = new List<string>();
            foreach (JsonElement clip in record.GetProperty("clips").EnumerateArray())
                digests.Add(clip.GetProperty("sha256").GetString());
            return Hex(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", digests))))[..12];
        }

        static List<JsonElement> Clips(string id, JsonElement record)
        {
            string at = "voices: " + id + ": voice.json: malformed: key \"";
            foreach (string k in RecordKeys)
            {
                bool nullable = Array.IndexOf(NullableKeys, k) >= 0;
                if (
                    !record.TryGetProperty(k, out JsonElement v)
                    || (
                        v.ValueKind != JsonValueKind.String
                        && !(nullable && v.ValueKind == JsonValueKind.Null)
                    )
                )
                    throw new JoinedInput.Stop(
                        2,
                        at + k + "\" missing or not a " + (nullable ? "string or null" : "string")
                    );
            }
            if (
                !record.TryGetProperty("clips", out JsonElement clips)
                || clips.ValueKind != JsonValueKind.Array
            )
                throw new JoinedInput.Stop(2, at + "clips\" missing or not a JSON array");
            var list = new List<JsonElement>();
            foreach (JsonElement clip in clips.EnumerateArray())
            {
                string k = "clips[" + list.Count + "]";
                if (clip.ValueKind != JsonValueKind.Object)
                    throw new JoinedInput.Stop(2, at + k + "\" missing or not a JSON object");
                foreach (
                    var (key, kind, type) in new[]
                    {
                        ("file", JsonValueKind.String, "string"),
                        ("speech", JsonValueKind.Array, "JSON array"),
                        ("sha256", JsonValueKind.String, "string"),
                    }
                )
                    if (!clip.TryGetProperty(key, out JsonElement v) || v.ValueKind != kind)
                        throw new JoinedInput.Stop(
                            2,
                            at + k + "." + key + "\" missing or not a " + type
                        );
                list.Add(clip);
            }
            return list;
        }

        static Surveyed Survey(List<string> ids, string audioRoot, List<Source> set)
        {
            var present = new List<(string Id, JsonElement Record)>();
            var missing = new List<(string Id, string Reason)>();
            string voices = audioRoot + "/voices";
            bool provisioned = false;
            if (Directory.Exists(voices))
                foreach (string d in Directory.GetDirectories(voices))
                    if (!Path.GetFileName(d).StartsWith('.') && File.Exists(d + "/voice.json"))
                        provisioned = true;
            if (!provisioned)
                return (present, missing, Baseline);

            foreach (string id in ids)
            {
                string dir = voices + "/" + id;
                if (!Directory.Exists(dir))
                {
                    missing.Add((id, "no directory"));
                    continue;
                }
                if (!File.Exists(dir + "/voice.json"))
                {
                    missing.Add((id, "no voice.json"));
                    continue;
                }
                string at = "voices: " + id + ": voice.json";
                JsonElement record = JoinedInput.ParseObject(
                    File.ReadAllText(dir + "/voice.json", JoinedInput.StrictUtf8),
                    at + ": malformed"
                );
                List<JsonElement> clips = Clips(id, record);
                string named = record.GetProperty("id").GetString();
                if (named != id)
                    throw new JoinedInput.Stop(2, at + " names \"" + named + "\"");
                for (int i = 0; i < Math.Max(clips.Count, set.Count); i++)
                {
                    string mine = i < clips.Count ? clips[i].GetProperty("file").GetString() : "(none)";
                    string theirs = i < set.Count ? set[i].C.File : "(none)";
                    if (mine != theirs)
                        throw new JoinedInput.Stop(
                            2,
                            at
                                + "'s clip "
                                + (i + 1)
                                + " is \""
                                + mine
                                + "\", the voiced set's \""
                                + theirs
                                + "\""
                        );
                }
                for (int i = 0; i < set.Count; i++)
                    foreach (string k in TextKeys)
                    {
                        bool mine = clips[i].TryGetProperty(k, out JsonElement x);
                        bool theirs = set[i].Raw.TryGetProperty(k, out JsonElement y);
                        if (mine != theirs || (mine && !JsonElement.DeepEquals(x, y)))
                            throw new JoinedInput.Stop(
                                2,
                                "voices: "
                                    + id
                                    + ": "
                                    + Stem(set[i].C)
                                    + ".wav: \""
                                    + k
                                    + "\" differs from its manifest"
                            );
                    }

                int absent = 0;
                string first = null;
                foreach (Source s in set)
                    if (!File.Exists(dir + "/" + Stem(s.C) + ".wav"))
                    {
                        absent++;
                        first ??= Stem(s.C) + ".wav";
                    }
                if (absent > 0)
                {
                    missing.Add(
                        (id, absent + "/" + set.Count + " listed clips absent, first " + first)
                    );
                    continue;
                }

                for (int i = 0; i < set.Count; i++)
                {
                    string name = Stem(set[i].C) + ".wav";
                    string wav = dir + "/" + name;
                    string where = "voices: " + id + ": " + name + ": ";
                    if (
                        Hex(SHA256.HashData(File.ReadAllBytes(wav)))
                        != clips[i].GetProperty("sha256").GetString()
                    )
                        throw new JoinedInput.Stop(2, where + "sha256 differs from voice.json");
                    short[] pcm;
                    try
                    {
                        pcm = Bench.ReadPcm(wav);
                    }
                    catch (JoinedInput.Stop stop)
                    {
                        throw new JoinedInput.Stop(
                            2,
                            where + "not 48 kHz mono 16-bit PCM: " + stop.Lines[0]
                        );
                    }
                    int max = 0;
                    foreach (short v in pcm)
                        max = Math.Max(max, Math.Abs((int)v));
                    double peak = max / 32767.0;
                    if (peak < PeakMin || peak > PeakMax)
                        throw new JoinedInput.Stop(
                            2,
                            where
                                + "peak "
                                + peak.ToString("F6", CultureInfo.InvariantCulture)
                                + " outside [0.04, 0.4]"
                        );
                }
                present.Add((id, record));
            }
            return (
                present,
                missing,
                "voices: "
                    + present.Count
                    + "/"
                    + ids.Count
                    + " named voices present, "
                    + present.Count * set.Count
                    + " clips written to voice/"
            );
        }

        static void WriteJson(string path, Action<Utf8JsonWriter> body)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew))
            {
                using (
                    var w = new Utf8JsonWriter(
                        stream,
                        new JsonWriterOptions
                        {
                            Indented = true,
                            NewLine = "\n",
                            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                        }
                    )
                )
                    body(w);
                stream.WriteByte((byte)'\n');
            }
        }

        static void Deliver(
            string outDir,
            string audioRoot,
            JsonElement harness,
            List<string> ids,
            List<Source> set,
            Surveyed surveyed
        )
        {
            string voice = outDir + "/voice";
            Directory.CreateDirectory(voice);
            var copies = new List<(string Name, string Id, Source S, JsonElement Clip)>();
            foreach (var (id, record) in surveyed.Present)
            {
                int i = 0;
                foreach (JsonElement clip in record.GetProperty("clips").EnumerateArray())
                {
                    Source s = set[i++];
                    string name = Stem(s.C) + "__" + id + ".wav";
                    File.Copy(
                        audioRoot + "/voices/" + id + "/" + Stem(s.C) + ".wav",
                        voice + "/" + name
                    );
                    copies.Add((name, id, s, clip));
                }
            }

            if (copies.Count > 0)
            {
                WriteJson(
                    voice + "/pin.json",
                    w =>
                    {
                        w.WriteStartObject();
                        foreach (JsonProperty p in harness.EnumerateObject())
                        {
                            if (p.Name != "cases")
                            {
                                p.WriteTo(w);
                                continue;
                            }
                            w.WriteStartArray("cases");
                            foreach (var k in copies)
                            {
                                w.WriteStartObject();
                                w.WriteString("file", k.Name);
                                w.WriteEndObject();
                            }
                            w.WriteEndArray();
                        }
                        w.WriteEndObject();
                    }
                );

                WriteJson(
                    voice + "/manifest.json",
                    w =>
                    {
                        w.WriteStartObject();
                        w.WriteString("voice", "voices.json");
                        w.WriteString("provenance", "bench-voices");
                        w.WriteStartArray("cases");
                        foreach (var k in copies)
                        {
                            w.WriteStartObject();
                            w.WriteString("file", "voice/" + k.Name);
                            w.WritePropertyName("speech");
                            k.Clip.GetProperty("speech").WriteTo(w);
                            foreach (JsonProperty p in k.S.Raw.EnumerateObject())
                                if (p.Name != "file" && p.Name != "speech")
                                    p.WriteTo(w);
                            w.WriteEndObject();
                        }
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                );

                JoinedInput.Manifest back = JoinedInput.ReadManifest(voice + "/manifest.json");
                try
                {
                    Bench.TruthCheck(back, outDir);
                }
                catch (JoinedInput.Stop)
                {
                    Directory.Delete(voice, true);
                    throw;
                }
            }

            WriteJson(
                voice + "/voices.json",
                w =>
                {
                    w.WriteStartObject();
                    w.WriteString("status", surveyed.Status);
                    w.WriteStartArray("named");
                    foreach (string id in ids)
                        w.WriteStringValue(id);
                    w.WriteEndArray();
                    w.WriteStartArray("present");
                    foreach (var (id, _) in surveyed.Present)
                        w.WriteStringValue(id);
                    w.WriteEndArray();
                    w.WriteStartArray("missing");
                    foreach (var (id, reason) in surveyed.Missing)
                    {
                        w.WriteStartObject();
                        w.WriteString("id", id);
                        w.WriteString("reason", reason);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartArray("voices");
                    foreach (var (_, record) in surveyed.Present)
                    {
                        w.WriteStartObject();
                        foreach (string k in RecordKeys)
                        {
                            w.WritePropertyName(k);
                            record.GetProperty(k).WriteTo(w);
                        }
                        w.WriteString("renderId", RenderId(record));
                        w.WriteNumber("clips", record.GetProperty("clips").GetArrayLength());
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartArray("clips");
                    foreach (var k in copies)
                    {
                        w.WriteStartObject();
                        w.WriteString("file", k.Name);
                        w.WriteString("source", k.S.C.Name);
                        w.WriteString("voice", k.Id);
                        w.WriteString("condition", "clean");
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
            );
        }

        internal static int Voice(
            string dumpPath,
            string manifestPath,
            string pinPath,
            string root,
            string harnessPin,
            string outDir,
            string voices,
            string negativesPath,
            string audioRoot
        )
        {
            List<string> ids = Pick(voices);
            OutCheck(outDir);
            Bench.FastPrelude(dumpPath, null, manifestPath, pinPath, root);
            Fresh(outDir);
            List<Source> set = Set(manifestPath, negativesPath);
            JsonElement harness = JoinedInput.ParseObject(
                File.ReadAllText(harnessPin, JoinedInput.StrictUtf8),
                harnessPin
            );
            Surveyed surveyed = Survey(ids, audioRoot, set);
            Deliver(outDir, audioRoot, harness, ids, set, surveyed);
            foreach (string id in ids)
            {
                foreach (var (p, record) in surveyed.Present)
                    if (p == id)
                        Console.Out.WriteLine(
                            "voices: "
                                + id
                                + ": "
                                + record.GetProperty("clips").GetArrayLength()
                                + " clips, render "
                                + RenderId(record)
                        );
                foreach (var (m, reason) in surveyed.Missing)
                    if (m == id)
                        Console.Out.WriteLine("voices: " + id + ": missing: " + reason);
            }
            Console.Out.WriteLine(surveyed.Status);
            return 0;
        }

        static byte[] ToyWav(short level)
        {
            var y = new short[14400 + 4800 + Rate];
            for (int i = 14400; i < 19200; i++)
                y[i] = level;
            var b = new byte[44 + 2 * y.Length];
            Encoding.ASCII.GetBytes("RIFF").CopyTo(b, 0);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4), 36 + 2 * y.Length);
            Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(b, 8);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(16), 16);
            BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(20), 1);
            BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(22), 1);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(24), Rate);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(28), Rate * 2);
            BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(32), 2);
            BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(34), 16);
            Encoding.ASCII.GetBytes("data").CopyTo(b, 36);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(40), 2 * y.Length);
            for (int i = 0; i < y.Length; i++)
                BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(44 + 2 * i), y[i]);
            return b;
        }

        internal static int Check()
        {
            const string all = "af_heart, af_bella, af_nicole, af_sarah, bf_emma, bf_isabella, am_michael, am_fenrir, am_puck, bm_george, bm_fable, bm_lewis";
            const string scratch = "stop 2: voices: --out must lie under .scratch/ (the voiced audio is written there): ";

            Bench.Expect("1", "Pick: all, in F1's order", string.Join(", ", Pick("all")), all);
            Bench.Expect("2", "Pick: two ids, run in F1's order", string.Join(", ", Pick("bf_emma,af_heart")), "af_heart, bf_emma");
            Bench.Expect("3", "Pick: a repeated id", Bench.Caught(() => string.Join(", ", Pick("af_heart,af_heart"))), "stop 2: voices: voice \"af_heart\" named twice");
            Bench.Expect("4", "Pick: an unknown id, the valid list", Bench.Caught(() => string.Join(", ", Pick("xx"))), "stop 2: voices: unknown voice \"xx\": valid: " + all);

            string OutChecked(string outDir) =>
                Bench.Caught(() =>
                {
                    OutCheck(outDir);
                    return "under .scratch/";
                });
            Bench.Expect("5", "OutCheck: outside .scratch/", OutChecked("/out-x"), scratch + "/out-x");
            Bench.Expect("6", "OutCheck: a .. segment", OutChecked(".scratch/a/../b"), scratch + ".scratch/a/../b");
            Bench.Expect("7", "OutCheck: under .scratch/", OutChecked(".scratch/v"), "under .scratch/");

            string dir = Directory.CreateTempSubdirectory("abrig-").FullName;
            try
            {
                Directory.CreateDirectory(dir + "/f/voice");
                Bench.Expect(
                    "8",
                    "Fresh: <out>/voice exists",
                    Bench.Caught(() =>
                    {
                        Fresh(dir + "/f");
                        return "fresh";
                    }),
                    "stop 2: voices: " + dir + "/f/voice exists: empty it first"
                );

                File.WriteAllText(dir + "/manifest.json", "{\"voice\":\"toy\",\"provenance\":\"toy\",\"cases\":[{\"file\":\"audio/tts/t.wav\",\"speech\":[{\"start\":100,\"end\":200}],\"category\":\"clean\",\"phrase\":\"toy\",\"peak\":0.2,\"expectedIntent\":\"\",\"expectedSlots\":[]}]}", JoinedInput.StrictUtf8);
                File.WriteAllText(dir + "/negatives.json", "{\"voice\":\"toy\",\"provenance\":\"toy\",\"cases\":[{\"file\":\"audio/negatives/n.wav\",\"speech\":[{\"start\":100,\"end\":200}],\"category\":\"negative-out-of-set\",\"phrase\":\"toy n\",\"peak\":0.2,\"expectedIntent\":\"\",\"expectedSlots\":[]}]}", JoinedInput.StrictUtf8);
                List<Source> set = Set(dir + "/manifest.json", dir + "/negatives.json");

                byte[] wav = ToyWav(6553);
                string sha = Hex(SHA256.HashData(wav));
                const string engine = "\"engine\":\"stand-in\",";
                string Clip(string file, string phrase, string peak, long end, string digest) =>
                    "{\"file\":\"" + file + "\",\"phrase\":\"" + phrase + "\",\"peak\":" + peak + ",\"speech\":[{\"start\":14400,\"end\":" + end + "}],\"realizedPeak\":0.199988,\"sha256\":\"" + digest + "\"}";
                string Record(string id, string head, string clips) =>
                    "{\"id\":\"" + id + "\",\"licence\":\"toy\",\"licenceSource\":\"toy\"," + head + "\"kokoroVersion\":null,\"misakiVersion\":null,\"modelSha256\":\"toy\",\"voicePackSha256\":null,\"clips\":[" + clips + "]}";
                string negative = Clip("audio/negatives/n.wav", "toy n", "0.2", 19200, sha);
                string Valid(string id, string tDigest) => Record(id, engine, Clip("audio/tts/t.wav", "toy", "0.2", 19200, tDigest) + "," + negative);
                string Cache(string name, string id, string record, byte[] t)
                {
                    string root = dir + "/" + name;
                    string v = root + "/voices/" + id;
                    Directory.CreateDirectory(v);
                    if (record != null)
                        File.WriteAllText(v + "/voice.json", record, JoinedInput.StrictUtf8);
                    if (t != null)
                        File.WriteAllBytes(v + "/t.wav", t);
                    File.WriteAllBytes(v + "/n.wav", wav);
                    return root;
                }
                string Looked(string root, params string[] named) =>
                    Bench.Caught(() =>
                    {
                        Surveyed s = Survey(new List<string>(named), root, set);
                        var parts = new List<string>();
                        foreach (var (id, reason) in s.Missing)
                            parts.Add(id + ": " + reason);
                        return s.Status + " | " + s.Present.Count + " present | " + (parts.Count == 0 ? "none missing" : string.Join(", ", parts));
                    });
                const string none = "voices: 0/1 named voices present, 0 clips written to voice/ | 0 present | ";
                const string stop = "stop 2: voices: af_heart: ";

                Bench.Expect("9", "Survey: no voices/", Looked(dir + "/s9", "af_heart"), Baseline + " | 0 present | none missing");

                string s10 = Cache("s10", ".af_heart.partial", Valid("af_heart", sha), wav);
                Directory.CreateDirectory(s10 + "/voices/af_heart");
                Bench.Expect("10", "Survey: only a dot directory has a record", Looked(s10, "af_heart"), Baseline + " | 0 present | none missing");

                Bench.Expect("11", "Survey: voice.json not an object", Looked(Cache("s11", "af_heart", "[]", wav), "af_heart"), stop + "voice.json: malformed: not a JSON object");
                Bench.Expect("12", "Survey: voice.json without engine", Looked(Cache("s12", "af_heart", Record("af_heart", "", Clip("audio/tts/t.wav", "toy", "0.2", 19200, sha) + "," + negative), wav), "af_heart"), stop + "voice.json: malformed: key \"engine\" missing or not a string");
                Bench.Expect("13", "Survey: the record names another id", Looked(Cache("s13", "af_heart", Valid("af_bella", sha), wav), "af_heart"), stop + "voice.json names \"af_bella\"");
                Bench.Expect("14", "Survey: a clip dropped from the record", Looked(Cache("s14", "af_heart", Record("af_heart", engine, negative), wav), "af_heart"), stop + "voice.json's clip 1 is \"audio/negatives/n.wav\", the voiced set's \"audio/tts/t.wav\"");
                Bench.Expect("15", "Survey: a text key differs", Looked(Cache("s15", "af_heart", Record("af_heart", engine, Clip("audio/tts/t.wav", "toy", "0.3", 19200, sha) + "," + negative), wav), "af_heart"), stop + "t.wav: \"peak\" differs from its manifest");

                Bench.Expect("16", "Survey: missing, no directory", Looked(Cache("s16", "af_bella", Valid("af_bella", sha), wav), "af_heart"), none + "af_heart: no directory");
                string s17 = Cache("s17", "af_bella", Valid("af_bella", sha), wav);
                Directory.CreateDirectory(s17 + "/voices/af_heart");
                Bench.Expect("17", "Survey: missing, no voice.json", Looked(s17, "af_heart"), none + "af_heart: no voice.json");
                Bench.Expect("18", "Survey: missing, a listed clip absent", Looked(Cache("s18", "af_heart", Valid("af_heart", sha), null), "af_heart"), none + "af_heart: 1/2 listed clips absent, first t.wav");

                byte[] flipped = (byte[])wav.Clone();
                flipped[^1] ^= 1;
                Bench.Expect("19", "Survey: a byte flipped", Looked(Cache("s19", "af_heart", Valid("af_heart", sha), flipped), "af_heart"), stop + "t.wav: sha256 differs from voice.json");
                byte[] slow = (byte[])wav.Clone();
                BinaryPrimitives.WriteInt32LittleEndian(slow.AsSpan(24), 24000);
                Bench.Expect("20", "Survey: rate 24000, sha re-recorded", Looked(Cache("s20", "af_heart", Valid("af_heart", Hex(SHA256.HashData(slow))), slow), "af_heart"), stop + "t.wav: not 48 kHz mono 16-bit PCM: " + dir + "/s20/voices/af_heart/t.wav: sample rate is 24000 Hz; 48000 Hz is required.");
                byte[] quiet = ToyWav(0);
                Bench.Expect("21", "Survey: peak 0", Looked(Cache("s21", "af_heart", Valid("af_heart", Hex(SHA256.HashData(quiet))), quiet), "af_heart"), stop + "t.wav: peak 0.000000 outside [0.04, 0.4]");
                byte[] loud = ToyWav(32767);
                Bench.Expect("22", "Survey: peak 32767", Looked(Cache("s22", "af_heart", Valid("af_heart", Hex(SHA256.HashData(loud))), loud), "af_heart"), stop + "t.wav: peak 1.000000 outside [0.04, 0.4]");

                JsonElement harness = JoinedInput.ParseObject("{\"gain\":-18,\"cases\":[{\"file\":\"x.wav\",\"expectedFinals\":[\"x\"]}]}", "toy pin");
                string Delivered(string root, string outDir, params string[] named)
                {
                    TextWriter was = Console.Out;
                    Console.SetOut(TextWriter.Null);
                    try
                    {
                        return Bench.Caught(() =>
                        {
                            var ids = new List<string>(named);
                            Deliver(outDir, root, harness, ids, set, Survey(ids, root, set));
                            return "delivered";
                        });
                    }
                    finally
                    {
                        Console.SetOut(was);
                    }
                }
                JsonElement Read(string path) => JoinedInput.ParseObject(File.ReadAllText(path, JoinedInput.StrictUtf8), path);
                string Names(JsonElement e)
                {
                    var names = new List<string>();
                    foreach (JsonProperty p in e.EnumerateObject())
                        names.Add(p.Name);
                    return string.Join(" ", names);
                }

                string d = Cache("d", "af_heart", Valid("af_heart", sha), wav);
                string o23 = dir + "/o23";
                string got23 = Delivered(d, o23, "af_heart");
                if (got23 == "delivered")
                {
                    var files = new List<string>();
                    foreach (string f in Directory.GetFiles(o23 + "/voice"))
                        files.Add(Path.GetFileName(f));
                    files.Sort(StringComparer.Ordinal);
                    JsonElement pin = Read(o23 + "/voice/pin.json");
                    var cases = new List<string>();
                    foreach (JsonElement c in pin.GetProperty("cases").EnumerateArray())
                        cases.Add(Names(c) + "=" + c.GetProperty("file").GetString());
                    got23 += " | " + string.Join(" ", files) + " | " + Names(pin) + " | " + string.Join(" ", cases);
                }
                Bench.Expect("23", "Deliver: the copies, pin.json without pins", got23, "delivered | manifest.json n__af_heart.wav pin.json t__af_heart.wav voices.json | gain cases | file=t__af_heart.wav file=n__af_heart.wav");

                string got24 = "no manifest.json";
                if (File.Exists(o23 + "/voice/manifest.json"))
                {
                    JoinedInput.Manifest back = JoinedInput.ReadManifest(o23 + "/voice/manifest.json");
                    var parts = new List<string>();
                    foreach (JoinedInput.ManifestCase c in back.Cases)
                        parts.Add(c.File + " " + c.Speech[0].Start + "-" + c.Speech[0].End + " " + c.Category + " " + c.Phrase);
                    got24 = string.Join(" | ", parts) + " | " + Read(o23 + "/voice/manifest.json").GetProperty("voice").GetString() + " " + back.Provenance;
                }
                Bench.Expect("24", "Deliver: manifest.json read back, the record's speech", got24, "voice/t__af_heart.wav 14400-19200 clean toy | voice/n__af_heart.wav 14400-19200 negative-out-of-set toy n | voices.json bench-voices");

                string o25 = dir + "/o25";
                string got25 = Delivered(d, o25, "af_heart", "af_bella");
                if (got25 == "delivered")
                {
                    JsonElement v = Read(o25 + "/voice/voices.json");
                    var named = new List<string>();
                    foreach (JsonElement e in v.GetProperty("named").EnumerateArray())
                        named.Add(e.GetString());
                    JsonElement voice = v.GetProperty("voices")[0];
                    JsonElement missing = v.GetProperty("missing")[0];
                    JsonElement clip = v.GetProperty("clips")[0];
                    got25 = v.GetProperty("status").GetString() + " | " + string.Join(" ", named) + " | " + v.GetProperty("present")[0].GetString() + " | " + missing.GetProperty("id").GetString() + ": " + missing.GetProperty("reason").GetString() + " | " + Names(voice) + " | " + voice.GetProperty("renderId").GetString() + " " + voice.GetProperty("clips").GetInt32() + " | " + clip.GetProperty("file").GetString() + " " + clip.GetProperty("source").GetString() + " " + clip.GetProperty("voice").GetString() + " " + clip.GetProperty("condition").GetString();
                }
                string render = Hex(SHA256.HashData(Encoding.UTF8.GetBytes(sha + "\n" + sha)))[..12];
                Bench.Expect("25", "Deliver: voices.json, one named voice missing", got25, "voices: 1/2 named voices present, 2 clips written to voice/ | af_heart af_bella | af_heart | af_bella: no directory | id licence licenceSource engine kokoroVersion misakiVersion modelSha256 voicePackSha256 renderId clips | " + render + " 2 | t__af_heart.wav t.wav af_heart clean");

                string dt = Cache("dt", "af_heart", Record("af_heart", engine, Clip("audio/tts/t.wav", "toy", "0.2", 19200 + 2000, sha) + "," + negative), wav);
                string o26 = dir + "/o26";
                Bench.Expect("26", "Deliver: end + 2000, the truth stop, no voice/", Delivered(dt, o26, "af_heart") + " | " + (Directory.Exists(o26 + "/voice") ? "voice/ kept" : "no voice/"), "stop 2: truth check failed on 1/2 clips: t__af_heart.wav | no voice/");
            }
            finally
            {
                Directory.Delete(dir, true);
            }

            Console.WriteLine();
            Console.WriteLine($"{Bench.checks - Bench.failures}/{Bench.checks} voice checks verified against known-value toys.");
            return Bench.failures == 0 ? 0 : 1;
        }
    }
}
