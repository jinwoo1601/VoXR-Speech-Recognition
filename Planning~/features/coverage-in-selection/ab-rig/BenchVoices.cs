// ============================================================================
// Purpose:  The bench's voice verbs: voice, which names the ids, surveys the voice cache before any write and delivers <out>/voice/ (the copies, pin.json, manifest.json, voices.json), and voice-check, its known-value toys; run's voice block read, scored per voice and built into the report's voice lines and a section per voice, never pooled
// Layer:    Planning.AbRig
// Owns:     BenchVoices (internal static class), BenchVoices.Inputs, BenchVoices.Part, BenchVoices.Result (internal sealed classes)
// Depends:  Bench, BenchConditions, BenchCurves, BenchMetrics, BenchReport, Joined, JoinedInput, JoinedScorer, VoxrSlotDefinition, VoxrCommandDefinition
// ============================================================================
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VoXR.Commands;
using Clip = AbRig.BenchConditions.Clip;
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
        internal sealed class Inputs
        {
            internal string DumpPath;
            internal string ManifestPath;
            internal string VoicesPath;
            internal string ConditionsPath;
            internal int? Exit;
            internal List<string> Named;
            internal string Status;
            internal readonly List<(string Id, JsonElement Record)> Present =
                new List<(string Id, JsonElement Record)>();
            internal readonly List<(string Id, string Reason)> Missing =
                new List<(string Id, string Reason)>();
            internal JoinedInput.Dump Dump;
            internal JoinedInput.Manifest Manifest;
            internal Dictionary<string, (string Source, string Voice, string Condition)> Clips;
            internal List<BenchConditions.Step> Steps = new List<BenchConditions.Step>();
            internal long EndCases;
        }

        internal sealed class Part
        {
            internal readonly List<BenchCurves.Entry> Positives = new List<BenchCurves.Entry>();
            internal readonly List<BenchCurves.Entry> Negatives = new List<BenchCurves.Entry>();
        }

        internal sealed class Result
        {
            internal string Id;
            internal JsonElement Record;
            internal readonly Part Clean = new Part();
            internal readonly Dictionary<string, Part> Crossed = new Dictionary<string, Part>(
                StringComparer.Ordinal
            );
        }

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
            "kokoroSpeed",
            "modelSha256",
            "voicePackSha256",
        };
        static readonly string[] NullableKeys = { "kokoroVersion", "misakiVersion", "kokoroSpeed", "voicePackSha256" };
        static readonly string[] TextKeys =
        {
            "phrase",
            "segments",
            "gapSeconds",
            "peak",
            "respell",
            "leadSilenceSeconds",
            "noiseFloorDbfs",
        };
        const string Baseline = "voices: baseline only — Kokoro not provisioned";
        const double PeakMin = 0.04;
        const double PeakMax = 0.4;
        const int Rate = 48000;

        internal static List<string> Pick(string spec)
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

        // The tree the rig was staged in: the nearest directory holding .git at or above its working directory.
        static string TreeRoot()
        {
            string root = Directory.GetCurrentDirectory();
            while (root != null && !Path.Exists(Path.Combine(root, ".git")))
                root = Path.GetDirectoryName(root);
            return root;
        }

        // bench.sh's rule: `.scratch/?*` from the tree's root.
        static void OutCheck(string outDir)
        {
            string root = TreeRoot();
            string under = root == null ? null : Path.Combine(root, ".scratch") + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(outDir);
            if (
                under == null
                || !full.StartsWith(under, StringComparison.OrdinalIgnoreCase)
                || full.Length == under.Length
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

        static List<Source> Set(string manifestPath, string negativesPath, bool pauses)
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
                    if (all || (spoken && (pauses || !c.Pause)))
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

        static Surveyed Survey(List<string> ids, string audioRoot, List<Source> set, bool pauses, int conditions)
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
                bool held =
                    record.TryGetProperty("pauses", out JsonElement mark) && mark.ValueKind == JsonValueKind.True;
                if (held != pauses)
                    throw new JoinedInput.Stop(
                        2,
                        at
                            + (
                                held
                                    ? " holds the pause cases: run with --voice-pauses, or render without --pauses"
                                    : " holds no pause cases: render with --pauses, or run without --voice-pauses"
                            )
                    );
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
            int clean = present.Count * set.Count;
            return (
                present,
                missing,
                "voices: "
                    + present.Count
                    + "/"
                    + ids.Count
                    + " named voices present, "
                    + (
                        conditions == 0 || clean == 0
                            ? clean + " clips written to voice/"
                            : clean * (1 + conditions)
                                + " clips written to voice/ ("
                                + clean
                                + " clean, "
                                + clean * conditions
                                + " conditioned)"
                    )
            );
        }

        static void Deliver(
            string outDir,
            string audioRoot,
            JsonElement harness,
            List<string> ids,
            List<Source> set,
            Surveyed surveyed,
            ulong seed,
            List<BenchConditions.Step> steps,
            BenchConditions.AddOns a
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
            var crossed = new List<(Clip K, JoinedInput.ManifestCase C, int Copy)>();

            void Manifest() =>
                BenchConditions.WriteJson(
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
                        foreach (var (k, c, _) in crossed)
                            BenchConditions.WriteCase(w, "voice/" + k.File, k.Speech, c);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                );

            if (copies.Count > 0)
            {
                Manifest();
                JoinedInput.Manifest back = JoinedInput.ReadManifest(voice + "/manifest.json");
                try
                {
                    Bench.TruthCheck(back, outDir);
                    if (steps != null)
                        for (int i = 0; i < back.Cases.Count; i++)
                        {
                            JoinedInput.ManifestCase c = back.Cases[i];
                            double[] source = BenchConditions.ToDouble(
                                Bench.ReadPcm(Path.Combine(outDir, c.File))
                            );
                            var speeds = new Dictionary<
                                int,
                                (double[] S1, (long Start, long End)[] Speech)
                            >();
                            foreach (BenchConditions.Step step in steps)
                            {
                                if (!speeds.TryGetValue(step.Speed, out var speed))
                                {
                                    speed = BenchConditions.Speeded(c, step, source);
                                    speeds.Add(step.Speed, speed);
                                }
                                Clip k = BenchConditions.SpeechClip(seed, c, step, speed, a);
                                BenchConditions.WriteWav(voice + "/" + k.File, k.Y);
                                k.Y = null;
                                crossed.Add((k, c, i));
                            }
                        }
                }
                catch (JoinedInput.Stop)
                {
                    Directory.Delete(voice, true);
                    throw;
                }
                if (steps != null)
                {
                    File.Delete(voice + "/manifest.json");
                    Manifest();
                    JoinedInput.ReadManifest(voice + "/manifest.json");
                    var clips = new List<Clip>();
                    foreach (JoinedInput.ManifestCase c in back.Cases)
                        clips.Add(BenchConditions.Clean(c, null));
                    foreach (var (k, _, _) in crossed)
                        clips.Add(k);
                    BenchConditions.WriteConditions(voice + "/conditions.json", seed, steps, a, clips);
                }

                BenchConditions.WriteJson(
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
                            foreach (var (k, _, _) in crossed)
                            {
                                w.WriteStartObject();
                                w.WriteString("file", k.File);
                                w.WriteEndObject();
                            }
                            w.WriteEndArray();
                        }
                        w.WriteEndObject();
                    }
                );
            }

            BenchConditions.WriteJson(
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
                    foreach (var (k, _, i) in crossed)
                    {
                        w.WriteStartObject();
                        w.WriteString("file", k.File);
                        w.WriteString("source", copies[i].S.C.Name);
                        w.WriteString("voice", copies[i].Id);
                        w.WriteString("condition", k.Condition);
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
            string audioRoot,
            string condition,
            string seedText,
            bool pauses
        )
        {
            List<string> ids = Pick(voices);
            OutCheck(outDir);
            ulong seed = 0;
            List<BenchConditions.Step> steps = null;
            if (condition != null)
            {
                seed = BenchConditions.ParseSeed(seedText);
                steps = BenchConditions.Steps(condition, Directory.Exists(audioRoot + "/game-audio"));
            }
            Bench.FastPrelude(dumpPath, null, manifestPath, pinPath, root);
            Fresh(outDir);
            List<Source> set = Set(manifestPath, negativesPath, pauses);
            JsonElement harness = JoinedInput.ParseObject(
                File.ReadAllText(harnessPin, JoinedInput.StrictUtf8),
                harnessPin
            );
            Surveyed surveyed = Survey(ids, audioRoot, set, pauses, steps == null ? 0 : steps.Count);
            BenchConditions.AddOns a =
                steps != null && surveyed.Present.Count > 0 ? BenchConditions.AddOnsAt(audioRoot) : null;
            Deliver(outDir, audioRoot, harness, ids, set, surveyed, seed, steps, a);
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
            if (a != null)
            {
                int clean = surveyed.Present.Count * set.Count;
                Console.Out.WriteLine(
                    "voices: crossed "
                        + Int(clean)
                        + " voiced clips x "
                        + Int(steps.Count)
                        + " conditions: "
                        + Int(clean * steps.Count)
                        + " conditioned clips written to voice/, seed "
                        + seed.ToString(CultureInfo.InvariantCulture)
                );
            }
            return 0;
        }

        static string Int(long v) => v.ToString(CultureInfo.InvariantCulture);

        static bool Negative(JoinedInput.ManifestCase c) =>
            c.Category == BenchConditions.OutOfSet || c.Category == BenchConditions.NearMiss;

        internal static void Read(Inputs x, BenchCurves.Inputs curves)
        {
            JsonElement v = JoinedInput.ParseObject(
                File.ReadAllText(x.VoicesPath, JoinedInput.StrictUtf8),
                x.VoicesPath
            );
            var named = new List<string>();
            foreach (JsonElement id in v.GetProperty("named").EnumerateArray())
                named.Add(id.GetString());
            if (string.Join(", ", named) != string.Join(", ", x.Named))
                throw new JoinedInput.Stop(
                    2,
                    "run: "
                        + x.VoicesPath
                        + ": written for voices "
                        + string.Join(", ", named)
                        + "; this run: "
                        + string.Join(", ", x.Named)
                        + ": a stale voice/"
                );
            x.Status = v.GetProperty("status").GetString();
            foreach (JsonElement r in v.GetProperty("voices").EnumerateArray())
                x.Present.Add((r.GetProperty("id").GetString(), r));
            foreach (JsonElement m in v.GetProperty("missing").EnumerateArray())
                x.Missing.Add((m.GetProperty("id").GetString(), m.GetProperty("reason").GetString()));
            x.Clips = new Dictionary<string, (string Source, string Voice, string Condition)>(
                StringComparer.Ordinal
            );
            foreach (JsonElement k in v.GetProperty("clips").EnumerateArray())
                x.Clips.Add(
                    k.GetProperty("file").GetString(),
                    (
                        k.GetProperty("source").GetString(),
                        k.GetProperty("voice").GetString(),
                        k.GetProperty("condition").GetString()
                    )
                );
            var present = new List<string>();
            foreach (var (id, _) in x.Present)
                present.Add(id);
            if ((x.Exit == null) != (present.Count == 0))
                throw new JoinedInput.Stop(
                    2,
                    "run: --voice-exit "
                        + (x.Exit == null ? "none" : Int(x.Exit.Value))
                        + ", but "
                        + x.VoicesPath
                        + (
                            present.Count == 0
                                ? " names no voice present"
                                : " names voices present: " + string.Join(", ", present)
                        )
                );
            if (curves == null && File.Exists(x.ConditionsPath))
                throw new JoinedInput.Stop(
                    2,
                    "run: " + x.ConditionsPath + " exists, but this run names no condition: a stale voice/"
                );
            if (present.Count == 0)
                return;

            if (curves != null)
            {
                if (!File.Exists(x.ConditionsPath))
                    throw new JoinedInput.Stop(
                        2,
                        "run: "
                            + x.ConditionsPath
                            + " does not exist, but this run names condition "
                            + curves.Condition
                            + ": a stale voice/"
                    );
                var crossed = new BenchCurves.Inputs
                {
                    DumpPath = x.DumpPath,
                    ManifestPath = x.ManifestPath,
                    ConditionsPath = x.ConditionsPath,
                    Verb = "run",
                    Exit = x.Exit.Value,
                    Condition = curves.Condition,
                    Seed = curves.Seed,
                    Pace = null,
                };
                BenchCurves.Read(crossed);
                x.Dump = crossed.Dump;
                x.Manifest = crossed.Manifest;
                x.Steps = crossed.Steps;
                x.EndCases = crossed.EndCases;
                var differ = new List<string>();
                foreach (KeyValuePair<string, (string Source, string Condition)> k in crossed.Clips)
                    if (x.Clips.TryGetValue(k.Key, out var clip) && clip.Condition != k.Value.Condition)
                        differ.Add(
                            "run: "
                                + x.VoicesPath
                                + ": clip \""
                                + k.Key
                                + "\" is condition "
                                + clip.Condition
                                + ", "
                                + x.ConditionsPath
                                + "'s "
                                + k.Value.Condition
                        );
                if (differ.Count > 0)
                    throw new JoinedInput.Stop(2, differ.ToArray());
            }
            else
            {
                JoinedInput.Dump dump = JoinedInput.ReadDump(x.DumpPath, null);
                if (dump.Schema != 2)
                    throw new JoinedInput.Stop(2, x.DumpPath + ": schema 1, no positions");
                JoinedInput.Manifest manifest = JoinedInput.ReadManifest(x.ManifestPath);
                JoinedInput.Join(dump, manifest, null, pinned: false);
                var failed = new List<string>();
                foreach (JoinedInput.DumpCase c in dump.Cases)
                    if (c.Failures.Count > 0)
                        failed.Add(
                            "run: voiced clip \"" + c.Name + "\": failed decode: " + string.Join("; ", c.Failures)
                        );
                if (failed.Count > 0)
                {
                    failed.Add("run: no report");
                    throw new JoinedInput.Stop(2, failed.ToArray());
                }
                string[] lines = JoinedInput.SplitLines(
                    File.ReadAllText(x.DumpPath, JoinedInput.StrictUtf8)
                );
                JsonElement end = JoinedInput.ParseObject(
                    lines[lines.Length - 1],
                    x.DumpPath + ":" + lines.Length
                );
                x.Dump = dump;
                x.Manifest = manifest;
                x.EndCases = end.GetProperty("cases").GetInt64();
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            var unjoined = new List<string>();
            foreach (JoinedInput.ManifestCase c in x.Manifest.Cases)
            {
                names.Add(c.Name);
                if (!x.Clips.TryGetValue(c.Name, out var clip))
                    unjoined.Add(
                        "run: " + x.ManifestPath + ": case \"" + c.Name + "\" is not in " + x.VoicesPath
                    );
                else if (!present.Contains(clip.Voice))
                    unjoined.Add(
                        "run: "
                            + x.VoicesPath
                            + ": clip \""
                            + c.Name
                            + "\" names voice \""
                            + clip.Voice
                            + "\", not present"
                    );
            }
            foreach (string file in x.Clips.Keys)
                if (!names.Contains(file))
                    unjoined.Add(
                        "run: " + x.VoicesPath + ": clip \"" + file + "\" is not in " + x.ManifestPath
                    );
            if (unjoined.Count > 0)
                throw new JoinedInput.Stop(2, unjoined.ToArray());
        }

        internal static List<Result> Score(
            Inputs x,
            JoinedInput.Pin pin,
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            long t
        )
        {
            var voices = new List<Result>();
            var byId = new Dictionary<string, Result>(StringComparer.Ordinal);
            foreach (var (id, record) in x.Present)
            {
                var voice = new Result { Id = id, Record = record };
                foreach (BenchConditions.Step step in x.Steps)
                    voice.Crossed.Add(step.Id, new Part());
                voices.Add(voice);
                byId.Add(id, voice);
            }
            if (x.Manifest == null)
                return voices;
            var dumpByCase = new Dictionary<string, JoinedInput.DumpCase>(StringComparer.Ordinal);
            foreach (JoinedInput.DumpCase d in x.Dump.Cases)
                dumpByCase.Add(d.Name, d);
            foreach (JoinedInput.ManifestCase c in x.Manifest.Cases)
            {
                JoinedInput.DumpCase d = dumpByCase[c.Name];
                JoinedScorer.Outcome s = Joined.ScoreRecogniser(c, d, slots, commands);
                Joined.AppliedGrammarGuard(c.Name, s.AppliedGrammar, pin);
                BenchReport.Case row = Bench.Row(
                    c,
                    d,
                    s,
                    t,
                    out string[] reference,
                    out JoinedInput.Word[] hypothesis
                );
                (string Source, string Voice, string Condition) clip = x.Clips[c.Name];
                Result voice = byId[clip.Voice];
                Part part = clip.Condition == "clean" ? voice.Clean : voice.Crossed[clip.Condition];
                (Negative(c) ? part.Negatives : part.Positives).Add(
                    new BenchCurves.Entry
                    {
                        C = c,
                        D = d,
                        S = s,
                        Reference = reference,
                        Hypothesis = hypothesis,
                        Row = row,
                        Source = clip.Source,
                        Condition = clip.Condition,
                    }
                );
            }
            return voices;
        }

        static string Text(JsonElement record, string key) =>
            record.GetProperty(key).ValueKind == JsonValueKind.Null
                ? "none"
                : record.GetProperty(key).GetString();

        static string Engine(JsonElement record) =>
            Text(record, "engine") == "kokoro" ? "Kokoro-82M" : "stand-in, not Kokoro";

        static string Head12(string digest) => digest.Length > 12 ? digest[..12] : digest;

        static string About(JsonElement record) =>
            "Voice "
            + Text(record, "id")
            + ": licence "
            + Text(record, "licence")
            + " ("
            + Text(record, "licenceSource")
            + "); engine "
            + Text(record, "engine")
            + "; kokoro "
            + Text(record, "kokoroVersion")
            + ", misaki "
            + Text(record, "misakiVersion")
            + ", speed "
            + Text(record, "kokoroSpeed")
            + "; model sha256 "
            + Head12(Text(record, "modelSha256"))
            + ", voice pack sha256 "
            + Head12(Text(record, "voicePackSha256"))
            + "; render "
            + Text(record, "renderId")
            + "; "
            + Int(record.GetProperty("clips").GetInt32())
            + " clips";

        static string Category(BenchReport.Case row) => row.Category.Length == 0 ? "-" : row.Category;

        static List<BenchCurves.Entry> Group(List<BenchCurves.Entry> entries, string category) =>
            entries.FindAll(e => e.C.Category == category);

        static int Phrases(List<BenchCurves.Entry> entries) =>
            BenchCurves.Phrases(BenchCurves.References(entries));

        static (string PerCase, string PerHour) Rated(List<BenchCurves.Entry> group)
        {
            int fires = 0;
            long samples = 0;
            double seconds = 0;
            foreach (BenchCurves.Entry e in group)
            {
                fires += BenchCurves.Fires(e.S);
                samples += e.D.Samples;
                seconds += (double)e.D.Samples / e.D.SampleRate;
            }
            (string PerCase, string PerHour) rate = BenchCurves.FalseFire(
                fires,
                group.Count,
                samples,
                group.Count > 0 ? group[0].D.SampleRate : 0
            );
            string n =
                " (n="
                + Int(Phrases(group))
                + " phrases, "
                + Int(group.Count)
                + " cases; fires "
                + Int(fires)
                + ", "
                + seconds.ToString("F1", CultureInfo.InvariantCulture)
                + " s)";
            return (rate.PerCase + n, rate.PerHour + n);
        }

        static List<(string Title, string[] Header, List<string[]> Rows)> Tables(
            Result voice,
            List<BenchConditions.Step> steps
        )
        {
            Part clean = voice.Clean;
            var all = new List<BenchCurves.Entry>(clean.Positives);
            all.AddRange(clean.Negatives);
            var latency = new List<string[]>();
            var accuracy = new List<string[]>();
            foreach (BenchCurves.Entry e in all)
            {
                BenchReport.Case r = e.Row;
                latency.Add(new[] { r.Name, Category(r), r.FirstPartial, r.Finals, r.CommandEvent });
                accuracy.Add(
                    new[] { r.Name, Category(r), r.Class, Int(r.FinalCount), Int(r.ExtraFires), r.Fired, r.Pending, r.Wer }
                );
            }

            List<BenchCurves.Entry> positives = clean.Positives;
            List<BenchCurves.Entry> withIntent = positives.FindAll(e =>
                !string.IsNullOrEmpty(e.C.ExpectedIntent)
            );
            List<BenchCurves.Entry> spoken = positives.FindAll(e => e.Reference.Length > 0);
            BenchMetrics.CommandScore command = BenchMetrics.Command(
                positives.ConvertAll(e => (e.S.Class, e.S.ExtraFires))
            );
            BenchMetrics.Scored scored = BenchMetrics.Score(
                spoken.ConvertAll(e => (e.Reference, e.Hypothesis))
            );
            int p = Phrases(positives);
            int pi = Phrases(withIntent);
            int w = Phrases(spoken);
            var totals = new List<string[]>();
            for (int k = 0; k < JoinedScorer.Classes.Length; k++)
                totals.Add(
                    new[]
                    {
                        JoinedScorer.Classes[k],
                        BenchCurves.Cell(Int(command.Counts[k]), p, positives.Count),
                    }
                );
            totals.Add(new[] { "Intent accuracy", BenchCurves.Cell(command.Intent, pi, withIntent.Count) });
            totals.Add(new[] { "Semantic accuracy", BenchCurves.Cell(command.Semantic, pi, withIntent.Count) });
            totals.Add(new[] { "Phantom rate", BenchCurves.Cell(command.Phantom, pi, withIntent.Count) });
            totals.Add(new[] { "Corpus WER", BenchCurves.Cell(scored.Wer, w, spoken.Count) });
            totals.Add(
                new[]
                {
                    "Word errors",
                    BenchCurves.Cell(
                        "S=" + Int(scored.S) + " D=" + Int(scored.D) + " I=" + Int(scored.I) + " N=" + Int(scored.N),
                        w,
                        spoken.Count
                    ),
                }
            );
            totals.Add(
                new[] { "ECE (" + Int(BenchMetrics.EceBins) + " bins)", BenchCurves.Cell(scored.Ece, w, spoken.Count) }
            );
            totals.Add(new[] { "NCE", BenchCurves.Cell(scored.Nce, w, spoken.Count) });

            var negatives = new List<string[]>();
            foreach (
                (string Name, List<BenchCurves.Entry> Group) g in new[]
                {
                    (BenchConditions.OutOfSet, Group(clean.Negatives, BenchConditions.OutOfSet)),
                    (BenchConditions.NearMiss, Group(clean.Negatives, BenchConditions.NearMiss)),
                    ("all negatives", clean.Negatives),
                }
            )
            {
                (string PerCase, string PerHour) rate = Rated(g.Group);
                negatives.Add(new[] { g.Name, rate.PerCase, rate.PerHour });
            }

            var tables = new List<(string Title, string[] Header, List<string[]> Rows)>
            {
                (voice.Id + " — latency", new[] { "Clip", "Category", "First partial", "Finals", "Command event" }, latency),
                (voice.Id + " — accuracy", new[] { "Clip", "Category", "Class", "Finals", "Extra fires", "Fired", "Pending", "WER" }, accuracy),
                (voice.Id + " — totals over its positives", new[] { "Total", "Value" }, totals),
                (voice.Id + " — negative set", new[] { "Group", "False fires per case", "False fires per hour" }, negatives),
            };

            var speeds = new List<List<BenchConditions.Step>>();
            foreach (BenchConditions.Step step in steps)
            {
                if (speeds.Count == 0 || speeds[^1][0].Speed != step.Speed || speeds[^1][0].Game != step.Game)
                    speeds.Add(new List<BenchConditions.Step>());
                speeds[^1].Add(step);
            }
            foreach (List<BenchConditions.Step> group in speeds)
            {
                string title =
                    voice.Id
                    + " — "
                    + (group[0].Game ? "SIR" : "Speed " + Int(group[0].Speed / 10) + "." + Int(group[0].Speed % 10));
                var curveHeader = new List<string> { "Metric", "clean" };
                var negativeHeader = new List<string> { "Group", "Rate", "clean" };
                var parts = new List<Part> { clean };
                foreach (BenchConditions.Step step in group)
                {
                    curveHeader.Add(step.Id);
                    negativeHeader.Add(step.Id);
                    parts.Add(voice.Crossed[step.Id]);
                }
                List<string[]> columns = parts.ConvertAll(part => BenchCurves.Column(part.Positives, part.Negatives));
                var curveRows = new List<string[]>();
                for (int m = 0; m < BenchCurves.Metrics.Length; m++)
                {
                    var row = new List<string> { BenchCurves.Metrics[m] };
                    foreach (string[] column in columns)
                        row.Add(column[m]);
                    curveRows.Add(row.ToArray());
                }
                tables.Add((title, curveHeader.ToArray(), curveRows));

                var negativeRows = new List<string[]>();
                foreach (string category in new[] { BenchConditions.OutOfSet, BenchConditions.NearMiss })
                {
                    var perCase = new List<string> { category, "per case" };
                    var perHour = new List<string> { category, "per hour" };
                    foreach (Part part in parts)
                    {
                        (string PerCase, string PerHour) rate = Rated(Group(part.Negatives, category));
                        perCase.Add(rate.PerCase);
                        perHour.Add(rate.PerHour);
                    }
                    negativeRows.Add(perCase.ToArray());
                    negativeRows.Add(perHour.ToArray());
                }
                tables.Add((title + " negatives", negativeHeader.ToArray(), negativeRows));
            }
            return tables;
        }

        internal static BenchReport.Voiced Section(Inputs x, List<Result> voices)
        {
            var section = new BenchReport.Voiced();
            section.Lines.Add(x.Status);
            if (x.Present.Count > 0 || x.Missing.Count > 0)
            {
                foreach (var (_, record) in x.Present)
                    section.Lines.Add(About(record));
                var missing = new List<string>();
                foreach (var (id, reason) in x.Missing)
                    missing.Add(id + " (" + reason + ")");
                section.Lines.Add("Missing voices: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            }
            section.Lines.Add(
                x.Present.Count == 0
                    ? "Voiced clips: 0, no voice present"
                    : "Voiced clips: "
                        + Int(x.Clips.Count)
                        + " scored, per voice "
                        + Int(x.Present[0].Record.GetProperty("clips").GetInt32())
                        + " clean clips"
                        + (x.Steps.Count == 0 ? "" : " and each under " + Int(x.Steps.Count) + " conditions")
            );
            section.Lines.Add(
                x.Exit == null
                    ? "Voiced harness: not run, no voiced clip"
                    : "Voiced harness exit: "
                        + Int(x.Exit.Value)
                        + "; dump end: cases "
                        + Int(x.EndCases)
                        + ", unpinned: voiced clips carry no expected finals, so no pass count"
            );
            var engines = new List<string>();
            foreach (var (_, record) in x.Present)
                if (!engines.Contains(Engine(record)))
                    engines.Add(Engine(record));
            section.Lines.Add(
                "Voices label: TTS-only ("
                    + (engines.Count == 0 ? "Kokoro-82M" : string.Join("; ", engines))
                    + "), provisional, per voice: each voice's figures stand alone, never pooled across voices, and never rank decoders"
            );
            foreach (Result voice in voices)
            {
                int positives = voice.Clean.Positives.Count;
                int negatives = voice.Clean.Negatives.Count;
                section.Voices.Add(
                    (
                        voice.Id,
                        "TTS-only ("
                            + Engine(voice.Record)
                            + "), provisional: voice "
                            + voice.Id
                            + "'s "
                            + Int(positives + negatives)
                            + " clips alone, "
                            + Int(positives)
                            + " positive and "
                            + Int(negatives)
                            + " negative (adr-0007's stand-in negatives)"
                            + (x.Steps.Count == 0 ? "" : ", each also under " + Int(x.Steps.Count) + " conditions")
                            + ". Latency offsets in s from the end of the clip's last speech segment, signed, per clip, no aggregate; none: no such stamp. Totals are over its positives; its negative set's false fires, first and extra, stand apart, never netted, and zero reads \"0 — set too easy\"."
                            + (
                                x.Steps.Count == 0
                                    ? ""
                                    : " Curves: one table per speed, a column per condition and this voice's clean clips as the clean column over the same cases, its negatives' false fires in a table apart."
                            )
                            + " Every figure states its n in phrases; none spans voices.",
                        Tables(voice, x.Steps)
                    )
                );
            }
            return section;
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
            string temp48 = Path.Combine(Path.GetTempPath(), ".scratch", "x");
            Bench.Expect("48", "OutCheck: a .scratch outside the tree", OutChecked(temp48), scratch + temp48);
            string bare49 = Path.Combine(TreeRoot(), ".scratch");
            Bench.Expect("49", "OutCheck: the tree's .scratch itself", OutChecked(bare49), scratch + bare49);
            string deep50 = Path.Combine(TreeRoot(), "Planning~", ".scratch", "x");
            Bench.Expect("50", "OutCheck: a .scratch below the tree's root", OutChecked(deep50), scratch + deep50);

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
                List<Source> set = Set(dir + "/manifest.json", dir + "/negatives.json", false);

                byte[] wav = ToyWav(6553);
                string sha = Hex(SHA256.HashData(wav));
                const string engine = "\"engine\":\"stand-in\",";
                string Clip(string file, string phrase, string peak, long end, string digest) =>
                    "{\"file\":\"" + file + "\",\"phrase\":\"" + phrase + "\",\"peak\":" + peak + ",\"speech\":[{\"start\":14400,\"end\":" + end + "}],\"realizedPeak\":0.199988,\"sha256\":\"" + digest + "\"}";
                string Record(string id, string head, string clips) =>
                    "{\"id\":\"" + id + "\",\"licence\":\"toy\",\"licenceSource\":\"toy\"," + head + "\"kokoroVersion\":null,\"misakiVersion\":null,\"kokoroSpeed\":null,\"modelSha256\":\"toy\",\"voicePackSha256\":null,\"clips\":[" + clips + "]}";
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
                string Looked(string root, params string[] named) => LookedFor(false, root, named);
                string LookedFor(bool pauses, string root, params string[] named) =>
                    Bench.Caught(() =>
                    {
                        Surveyed s = Survey(new List<string>(named), root, set, pauses, 0);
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
                            Deliver(outDir, root, harness, ids, set, Survey(ids, root, set, false, 0), 0, null, null);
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
                Bench.Expect("25", "Deliver: voices.json, one named voice missing", got25, "voices: 1/2 named voices present, 2 clips written to voice/ | af_heart af_bella | af_heart | af_bella: no directory | id licence licenceSource engine kokoroVersion misakiVersion kokoroSpeed modelSha256 voicePackSha256 renderId clips | " + render + " 2 | t__af_heart.wav t.wav af_heart clean");

                string dt = Cache("dt", "af_heart", Record("af_heart", engine, Clip("audio/tts/t.wav", "toy", "0.2", 19200 + 2000, sha) + "," + negative), wav);
                string o26 = dir + "/o26";
                Bench.Expect("26", "Deliver: end + 2000, the truth stop, no voice/", Delivered(dt, o26, "af_heart") + " | " + (Directory.Exists(o26 + "/voice") ? "voice/ kept" : "no voice/"), "stop 2: truth check failed on 1/2 clips: t__af_heart.wav | no voice/");

                string a64 = new string('a', 64);
                string b64 = new string('b', 64);
                string record27 = "{\"id\":\"af_heart\",\"licence\":\"Apache-2.0\",\"licenceSource\":\"toy\",\"engine\":\"kokoro\",\"kokoroVersion\":\"0.9.4\",\"misakiVersion\":\"0.9.4\",\"kokoroSpeed\":\"0.8\",\"modelSha256\":\"" + a64 + "\",\"voicePackSha256\":\"" + b64 + "\",\"renderId\":\"0123456789ab\",\"clips\":4}";
                Inputs Sidecar(string name, string named, string voices, string missing, int? exit, params string[] run)
                {
                    string path = dir + "/" + name + ".json";
                    File.WriteAllText(path, "{\"status\":\"toy\",\"named\":[" + named + "],\"present\":[],\"missing\":[" + missing + "],\"voices\":[" + voices + "],\"clips\":[]}", JoinedInput.StrictUtf8);
                    return new Inputs { VoicesPath = path, ConditionsPath = dir + "/" + name + "-conditions.json", Exit = exit, Named = new List<string>(run) };
                }
                string ReadOf(Inputs x) =>
                    Bench.Caught(() =>
                    {
                        BenchVoices.Read(x, null);
                        return "read";
                    });
                Bench.Expect("27", "Read: voices.json named other voices", ReadOf(Sidecar("r27", "\"af_heart\"", "", "", null, "af_heart", "af_bella")), "stop 2: run: " + dir + "/r27.json: written for voices af_heart; this run: af_heart, af_bella: a stale voice/");
                Bench.Expect("28", "Read: --voice-exit none, a voice present", ReadOf(Sidecar("r28", "\"af_heart\"", record27, "", null, "af_heart")), "stop 2: run: --voice-exit none, but " + dir + "/r28.json names voices present: af_heart");

                Inputs baseline = Sidecar("r29", "\"af_heart\"", "", "", null, "af_heart");
                string got29 = ReadOf(baseline);
                if (got29 == "read")
                    got29 = string.Join(" | ", Section(baseline, Score(baseline, null, null, null, 0)).Lines);
                Bench.Expect("29", "Section: baseline only, the header lines", got29, "toy | Voiced clips: 0, no voice present | Voiced harness: not run, no voiced clip | Voices label: TTS-only (Kokoro-82M), provisional, per voice: each voice's figures stand alone, never pooled across voices, and never rank decoders");

                JoinedInput.Word[] Words(string spec)
                {
                    var words = new List<JoinedInput.Word>();
                    foreach (string item in spec.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        int at = item.LastIndexOf('@');
                        words.Add(new JoinedInput.Word { Text = item[..at], Conf = float.Parse(item[(at + 1)..], CultureInfo.InvariantCulture) });
                    }
                    return words.ToArray();
                }
                BenchCurves.Entry Toy(string name, string category, string intent, string cls, int fires, string phrase, string hyp, long samples) =>
                    new BenchCurves.Entry
                    {
                        C = new JoinedInput.ManifestCase { Name = name, Category = category, ExpectedIntent = intent, Phrase = phrase },
                        D = new JoinedInput.DumpCase { Name = name, Samples = samples, SampleRate = Rate },
                        S = new JoinedScorer.Outcome { Class = cls, FireTimes = new double[fires], ExtraFires = Math.Max(0, fires - 1) },
                        Reference = BenchMetrics.Reference(phrase, null),
                        Hypothesis = Words(hyp),
                        Row = new BenchReport.Case { Name = name, Category = category, Class = cls, FirstPartial = "-0.100", Finals = "+0.200", CommandEvent = "none", FinalCount = 1, Pending = "-", Wer = "0.0000" },
                        Source = name,
                        Condition = "clean",
                    };
                var voice30 = new Result { Id = "af_heart", Record = JoinedInput.ParseObject(record27, "toy record") };
                voice30.Clean.Positives.Add(Toy("p1__af_heart.wav", "clean", "fire", "correct-fire", 1, "fire", "fire@1", Rate));
                voice30.Clean.Positives.Add(Toy("p2__af_heart.wav", "clean", "cease_fire", "missed", 0, "cease fire", "cease@0.5", Rate));
                voice30.Clean.Negatives.Add(Toy("n1__af_heart.wav", BenchConditions.OutOfSet, "", "correct-no-fire", 0, "stand by", "", 2 * Rate));
                voice30.Clean.Negatives.Add(Toy("n2__af_heart.wav", BenchConditions.NearMiss, "", "false-fire", 2, "hold fire", "", Rate));
                var x30 = new Inputs { Status = "voices: 1/2 named voices present, 4 clips written to voice/", Exit = 1, EndCases = 4, Clips = new Dictionary<string, (string Source, string Voice, string Condition)>(StringComparer.Ordinal) };
                x30.Present.Add(("af_heart", voice30.Record));
                x30.Missing.Add(("af_bella", "no directory"));
                foreach (string name in new[] { "p1", "p2", "n1", "n2" })
                    x30.Clips.Add(name + "__af_heart.wav", (name + ".wav", "af_heart", "clean"));
                BenchReport.Voiced section30 = Section(x30, new List<Result> { voice30 });
                Bench.Expect("30", "Section: one voice present, one missing, the header lines", string.Join(" | ", section30.Lines), "voices: 1/2 named voices present, 4 clips written to voice/ | Voice af_heart: licence Apache-2.0 (toy); engine kokoro; kokoro 0.9.4, misaki 0.9.4, speed 0.8; model sha256 aaaaaaaaaaaa, voice pack sha256 bbbbbbbbbbbb; render 0123456789ab; 4 clips | Missing voices: af_bella (no directory) | Voiced clips: 4 scored, per voice 4 clean clips | Voiced harness exit: 1; dump end: cases 4, unpinned: voiced clips carry no expected finals, so no pass count | Voices label: TTS-only (Kokoro-82M), provisional, per voice: each voice's figures stand alone, never pooled across voices, and never rank decoders");
                var tables30 = section30.Voices[0].Tables;
                Bench.Expect("31", "Section: the tables, a row per clip", string.Join(" | ", tables30.ConvertAll(t => t.Title + " " + t.Rows.Count)), "af_heart — latency 4 | af_heart — accuracy 4 | af_heart — totals over its positives 13 | af_heart — negative set 3");
                var totals30 = tables30[2].Rows;
                Bench.Expect("32", "Section: totals over the positives, each with its n", string.Join(" | ", totals30[0][1], totals30[4][1], totals30[6][1], totals30[9][1], totals30[10][1], totals30[11][1], totals30[12][1]), "1 (n=2 phrases, 2 cases) | 1 (n=2 phrases, 2 cases) | 0.5000 (n=2 phrases, 2 cases) | 0.3333 (n=2 phrases, 2 cases) | S=0 D=1 I=0 N=3 (n=2 phrases, 2 cases) | 0.2500 (n=2 phrases, 2 cases) | undefined (all words right) (n=2 phrases, 2 cases)");
                var negatives30 = tables30[3].Rows;
                Bench.Expect("33", "Section: the negative set's false fires apart, by group", string.Join(" | ", negatives30[0][1], negatives30[1][1], negatives30[1][2], negatives30[2][1], negatives30[2][2]), "0 — set too easy (n=1 phrases, 1 cases; fires 0, 2.0 s) | 2.0000 (n=1 phrases, 1 cases; fires 2, 1.0 s) | 7200.0000 (n=1 phrases, 1 cases; fires 2, 1.0 s) | 1.0000 (n=2 phrases, 2 cases; fires 2, 3.0 s) | 2400.0000 (n=2 phrases, 2 cases; fires 2, 3.0 s)");

                Inputs stale34 = Sidecar("r34", "\"af_heart\"", "", "", null, "af_heart");
                File.WriteAllText(stale34.ConditionsPath, "{}", JoinedInput.StrictUtf8);
                Bench.Expect("34", "Read: voice/conditions.json, no condition named", ReadOf(stale34), "stop 2: run: " + dir + "/r34-conditions.json exists, but this run names no condition: a stale voice/");
                Inputs stale53 = Sidecar("r53", "\"af_heart\"", record27, "", 0, "af_heart");
                Bench.Expect(
                    "53",
                    "Read: a condition named, no voice/conditions.json",
                    Bench.Caught(() =>
                    {
                        BenchVoices.Read(stale53, new BenchCurves.Inputs { Condition = "s1.0-snr10" });
                        return "read";
                    }),
                    "stop 2: run: " + dir + "/r53-conditions.json does not exist, but this run names condition s1.0-snr10: a stale voice/"
                );

                var voice52 = new Result { Id = "af_heart", Record = JoinedInput.ParseObject(record27.Replace("\"engine\":\"kokoro\"", "\"engine\":\"stand-in\""), "toy record") };
                var x52 = new Inputs { Status = "toy", Exit = 0, EndCases = 0, Clips = new Dictionary<string, (string Source, string Voice, string Condition)>(StringComparer.Ordinal) };
                x52.Present.Add(("af_heart", voice52.Record));
                BenchReport.Voiced section52 = Section(x52, new List<Result> { voice52 });
                Bench.Expect("52", "Section: a stand-in voice's labels", section52.Lines[^1] + " | " + section52.Voices[0].Intro[..section52.Voices[0].Intro.IndexOf(" alone")], "Voices label: TTS-only (stand-in, not Kokoro), provisional, per voice: each voice's figures stand alone, never pooled across voices, and never rank decoders | TTS-only (stand-in, not Kokoro), provisional: voice af_heart's 0 clips");

                string step35 = "s1.0-snr20";
                voice30.Crossed.Add(step35, new Part());
                BenchCurves.Entry p35 = Toy("p1__af_heart__" + step35 + ".wav", "clean", "fire", "missed", 0, "fire", "", Rate);
                BenchCurves.Entry n35 = Toy("n2__af_heart__" + step35 + ".wav", BenchConditions.NearMiss, "", "false-fire", 1, "hold fire", "", Rate);
                voice30.Crossed[step35].Positives.Add(p35);
                voice30.Crossed[step35].Negatives.Add(n35);
                x30.Steps = BenchConditions.Steps(step35, false);
                var tables35 = Section(x30, new List<Result> { voice30 }).Voices[0].Tables;
                Bench.Expect("35", "Section crossed: a curve and its negatives per speed", string.Join(" | ", tables35.ConvertAll(t => t.Title + " " + string.Join(",", t.Header))), "af_heart — latency Clip,Category,First partial,Finals,Command event | af_heart — accuracy Clip,Category,Class,Finals,Extra fires,Fired,Pending,WER | af_heart — totals over its positives Total,Value | af_heart — negative set Group,False fires per case,False fires per hour | af_heart — Speed 1.0 Metric,clean,s1.0-snr20 | af_heart — Speed 1.0 negatives Group,Rate,clean,s1.0-snr20");
                var curve35 = tables35[4].Rows;
                var negative35 = tables35[5].Rows;
                Bench.Expect("36", "Section crossed: the clean column is the voice's clean clips", string.Join(" | ", curve35[0][1], curve35[0][2], curve35[6][1], curve35[6][2]), "0.5000 (n=2 phrases, 2 cases) | 0.0000 (n=1 phrases, 1 cases) | 1.0000 (n=2 phrases, 2 cases) | 1.0000 (n=1 phrases, 1 cases)");
                Bench.Expect("37", "Section crossed: negatives by group, per case and per hour", string.Join(" | ", negative35[0][2], negative35[0][3], negative35[3][3]), "0 — set too easy (n=1 phrases, 1 cases; fires 0, 2.0 s) | undefined (no negative cases) (n=0 phrases, 0 cases; fires 0, 0.0 s) | 3600.0000 (n=1 phrases, 1 cases; fires 1, 1.0 s)");

                string Respelt(string name, string respell)
                {
                    string path = dir + "/" + name + ".json";
                    File.WriteAllText(path, "{\"provenance\":\"toy\",\"cases\":[{\"file\":\"audio/tts/t.wav\",\"segments\":[\"set pdc\",\"to defensive\"],\"respell\":" + respell + ",\"expectedIntent\":\"\",\"expectedSlots\":[]}]}", JoinedInput.StrictUtf8);
                    return Bench.Caught(() => JoinedInput.ReadManifest(path).Cases[0].Segments[0]);
                }
                string refused = "stop 2: " + dir + "/m{0}.json: case \"audio/tts/t.wav\": key `respell`";
                Bench.Expect("38", "Manifest: respell a word of a segment, unscored", Respelt("m38", "{\"pdc\":\"p d c\"}"), "set pdc");
                Bench.Expect("39", "Manifest: respell not an object", Respelt("m39", "[\"pdc\"]"), string.Format(refused, 39) + " is not an object of word to spoken text");
                Bench.Expect("40", "Manifest: respell to an empty string", Respelt("m40", "{\"pdc\":\"\"}"), string.Format(refused, 40) + ": \"pdc\" is not respelt as a non-empty string");
                Bench.Expect("41", "Manifest: respell a word not in the case", Respelt("m41", "{\"set pdc\":\"p d c\"}"), string.Format(refused, 41) + ": \"set pdc\" is not a word of its phrase or segments");
                string respelt42 = Clip("audio/tts/t.wav", "toy", "0.2", 19200, sha).Replace("\"peak\":0.2,", "\"peak\":0.2,\"respell\":{\"toy\":\"toi\"},");
                Bench.Expect("42", "Survey: rendered with a respelling the manifest lacks", Looked(Cache("s42", "af_heart", Record("af_heart", engine, respelt42 + "," + negative), wav), "af_heart"), stop + "t.wav: \"respell\" differs from its manifest");
                Bench.Expect("43", "Survey: rendered with the pauses, run without", Looked(Cache("s43", "af_heart", Valid("af_heart", sha).Replace("\"clips\":", "\"pauses\":true,\"clips\":"), wav), "af_heart"), stop + "voice.json holds the pause cases: run with --voice-pauses, or render without --pauses");
                Bench.Expect("44", "Survey: rendered without the pauses, run with", LookedFor(true, Cache("s44", "af_heart", Valid("af_heart", sha), wav), "af_heart"), stop + "voice.json holds no pause cases: render with --pauses, or run without --voice-pauses");
                File.WriteAllText(dir + "/m46.json", "{\"provenance\":\"toy\",\"cases\":[{\"file\":\"audio/tts/p.wav\",\"category\":\"pause-lead\",\"firstWord\":\"fire\",\"phrase\":\"fire\",\"expectedIntent\":\"\",\"expectedSlots\":[]},{\"file\":\"audio/tts/t.wav\",\"category\":\"clean\",\"phrase\":\"toy\",\"expectedIntent\":\"\",\"expectedSlots\":[]},{\"file\":\"audio/tts/l.wav\",\"category\":\"ladder\",\"segments\":[\"a\",\"b\"],\"expectedIntent\":\"\",\"expectedSlots\":[]}]}", JoinedInput.StrictUtf8);
                string Named46(bool pauses) => string.Join(" ", Set(dir + "/m46.json", dir + "/negatives.json", pauses).ConvertAll(s => s.C.Name));
                Bench.Expect("45", "Set: the pause cases only with the flag, manifest order", Named46(false) + " | " + Named46(true), "t.wav n.wav | p.wav t.wav l.wav n.wav");
                Bench.Expect("46", "Survey: rendered and run with the pauses", LookedFor(true, Cache("s45", "af_heart", Valid("af_heart", sha).Replace("\"clips\":", "\"pauses\":true,\"clips\":"), wav), "af_heart"), "voices: 1/1 named voices present, 2 clips written to voice/ | 1 present | none missing");
                string lead47 = Clip("audio/tts/t.wav", "toy", "0.2", 19200, sha).Replace("\"peak\":0.2,", "\"peak\":0.2,\"leadSilenceSeconds\":2.0,");
                Bench.Expect("47", "Survey: rendered with a lead silence the manifest lacks", Looked(Cache("s47", "af_heart", Record("af_heart", engine, lead47 + "," + negative), wav), "af_heart"), stop + "t.wav: \"leadSilenceSeconds\" differs from its manifest");
                Bench.Expect("51", "Survey: a crossed run counts every clip", Survey(new List<string> { "af_heart" }, Cache("s51", "af_heart", Valid("af_heart", sha), wav), set, false, 3).Status, "voices: 1/1 named voices present, 8 clips written to voice/ (2 clean, 6 conditioned)");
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
