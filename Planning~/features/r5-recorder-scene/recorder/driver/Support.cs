// ============================================================================
// Purpose:  The driver's harness around Core: the fixtures, a feeder that hands a
//           session samples in uneven chunks as the tap would, take recording, and
//           readers for what a session wrote
// Layer:    Planning.R5RecorderScene.Driver
// Owns:     CaseFailure (exception), Ctx, Feeder, Recorded, Written (classes)
// Depends:  R5Recorder Core (RecorderSession, PromptList, PinnedGrammar, Json)
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using R5Recorder;

namespace R5Driver
{
    sealed class CaseFailure : Exception
    {
        public CaseFailure(string message) : base(message) { }
    }

    sealed class Ctx
    {
        public static readonly DateTime Started = new DateTime(2026, 12, 14, 10, 5, 0, DateTimeKind.Utc);

        public readonly string Repo;
        public readonly string Out;
        public readonly byte[] PromptFileBytes;
        public readonly PromptList Prompts;
        public readonly PinnedGrammar Grammar;
        public readonly string ExpectationsText;
        public readonly DeviceFacts Device;
        readonly Dictionary<string, float[]> _speech = new Dictionary<string, float[]>();

        public string Case;
        public int Failures;

        // Left by the store case for the grammar and order cases.
        public RecorderSession StoreSession;
        public List<string> StorePresented;

        public Ctx(string repo, string output)
        {
            Repo = repo;
            Out = output;
            PromptFileBytes = File.ReadAllBytes(Path.Combine(repo, "Tests~", "Fixtures", "prompts-pilot.json"));
            Prompts = PromptList.FromFileBytes(PromptFileBytes);
            ExpectationsText = File.ReadAllText(Path.Combine(repo, "NativeBridge~", "harness", "expectations.json"));
            Grammar = PinnedGrammar.FromExpectations(ExpectationsText);
            var package = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(repo, "package.json")));
            Device = new DeviceFacts("desktop driver", RuntimeInformation.OSDescription, (string)package["version"],
                "none (desktop driver)");
        }

        public string CasesRoot => Path.Combine(Out, "cases", "sessions");

        public void Check(bool ok, string what, string detail = null)
        {
            if (ok)
            {
                Console.WriteLine($"ok {Case}: {what}");
                return;
            }
            Console.WriteLine($"FAIL {Case}: {what}" + (string.IsNullOrEmpty(detail) ? "" : ": " + detail));
            Failures++;
        }

        public static void Must(bool accepted, string what)
        {
            if (!accepted)
                throw new CaseFailure(what + " was refused");
        }

        public RecorderSession Start(string sessionsRoot, SessionSetup setup)
        {
            if (!RecorderSession.TryStart(sessionsRoot, setup, Device, Prompts, Grammar, Started, out RecorderSession s,
                    out string refusal))
                throw new CaseFailure($"starting {setup.SessionId} was refused: {refusal}");
            return s;
        }

        // The prompt's TTS fixture, as the floats a tap would deliver.
        public float[] Speech(string promptId)
        {
            if (_speech.TryGetValue(promptId, out float[] cached))
                return cached;
            string path = Path.Combine(Repo, "Tests~", "Fixtures", "audio", "tts", promptId + ".wav");
            short[] pcm = Wav.ReadPcm16(path).Samples;
            var floats = new float[pcm.Length];
            for (int i = 0; i < pcm.Length; i++)
                floats[i] = pcm[i] / 32767f;
            return _speech[promptId] = floats;
        }
    }

    // Feeds a session in uneven chunks, as the tap drains, over a seeded noise
    // floor near -60 dBFS.
    sealed class Feeder
    {
        static readonly int[] Chunks = { 480, 1024, 333, 4096, 77, 2048, 911, 8192 };
        const double NoiseRms = 0.001;

        readonly Random _noise;
        readonly bool _addNoise;
        int _chunk;

        public Feeder(int seed, bool addNoise = true)
        {
            _noise = new Random(seed);
            _addNoise = addNoise;
        }

        public int Fed { get; set; }

        // Feeds samples until they run out or stop says so; returns how many it fed.
        public int Feed(RecorderSession s, float[] samples, Func<bool> stop = null)
        {
            int at = 0;
            while (at < samples.Length && (stop == null || !stop()))
            {
                int n = Math.Min(Chunks[_chunk++ % Chunks.Length], samples.Length - at);
                var chunk = new float[n];
                for (int i = 0; i < n; i++)
                    chunk[i] = samples[at + i] + (_addNoise ? Gauss() : 0f);
                s.Feed(chunk, n);
                at += n;
            }
            Fed += at;
            return at;
        }

        public int FeedNoise(RecorderSession s, int count) => Feed(s, new float[count]);

        // One chunk of the floor.
        public int FeedChunk(RecorderSession s) => FeedNoise(s, Chunks[_chunk % Chunks.Length]);

        float Gauss()
        {
            double u1 = 1.0 - _noise.NextDouble();
            double u2 = _noise.NextDouble();
            return (float)(NoiseRms * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2));
        }
    }

    // Where the driver showed the cue and pressed done, counted in samples fed
    // since the take began.
    sealed class Recorded
    {
        public int Cue;
        public int Press = -1;
    }

    static class Takes
    {
        // A take as a speaker gives it: the lead until the cue is due, the speech,
        // the done press (spoken prompts), then the floor until the tail completes.
        public static Recorded Record(RecorderSession s, Feeder f, float[] speech)
        {
            Ctx.Must(s.BeginTake(), "BeginTake");
            f.Fed = 0;
            while (!s.CueDue)
                f.FeedChunk(s);
            var r = new Recorded { Cue = f.Fed };
            Ctx.Must(s.MarkCue(), "MarkCue");
            f.Feed(s, speech, () => s.Stage == Stage.Review);
            if (s.Stage == Stage.Speaking && s.View.PromptKind != PromptKind.Silence)
            {
                r.Press = f.Fed;
                Ctx.Must(s.PressDone(), "PressDone");
            }
            while (s.Stage != Stage.Review)
                f.FeedChunk(s);
            return r;
        }

        // A short take of the floor alone: 0.1 s spoken between the cue and done.
        public static Recorded Short(RecorderSession s, Feeder f) => Record(s, f, new float[4800]);

        public static void Enroll(Ctx x, RecorderSession s, Feeder f)
        {
            s.SetTapArmed(true);
            f.Feed(s, x.Speech("cease_fire"), () => s.Stage != Stage.Enrolling);
            if (s.Stage != Stage.Ready)
                throw new CaseFailure($"{s.SessionId}: enrollment did not pass on fixture audio");
        }
    }

    // What a session folder holds, read back from disk.
    sealed class Written
    {
        public readonly string Folder;
        public readonly Dictionary<string, object> Header;
        public readonly List<Dictionary<string, object>> Records = new List<Dictionary<string, object>>();
        public readonly List<string> RecordLines = new List<string>();
        public readonly string[] Wavs;

        public Written(string folder)
        {
            Folder = folder;
            string[] lines = File.ReadAllText(Path.Combine(folder, "log.jsonl"), Encoding.UTF8)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Header = (Dictionary<string, object>)Json.Parse(lines[0]);
            foreach (string line in lines.Skip(1))
            {
                RecordLines.Add(line);
                Records.Add((Dictionary<string, object>)Json.Parse(line));
            }
            Wavs = Directory.GetFiles(folder, "*.wav").Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();
        }

        public Dictionary<string, object> Take(string prompt, int take) =>
            Records.FirstOrDefault(r => (string)r["prompt"] == prompt && Convert.ToInt32(r["take"]) == take);

        public List<Dictionary<string, object>> TakesOf(string prompt) =>
            Records.Where(r => (string)r["prompt"] == prompt).ToList();

        public static int Int(Dictionary<string, object> r, string key) => Convert.ToInt32(r[key]);
    }

    sealed class Wav
    {
        public int Rate;
        public int Channels;
        public int Bits;
        public int Format;
        public short[] Samples;

        // Reads a RIFF WAV's fmt and data chunks; the driver's own reader, not Core's encoder.
        public static Wav ReadPcm16(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE")
                throw new CaseFailure($"{path}: not a RIFF WAVE file");
            var wav = new Wav();
            int at = 12;
            while (at + 8 <= b.Length)
            {
                string id = Encoding.ASCII.GetString(b, at, 4);
                int size = BitConverter.ToInt32(b, at + 4);
                if (id == "fmt ")
                {
                    wav.Format = BitConverter.ToInt16(b, at + 8);
                    wav.Channels = BitConverter.ToInt16(b, at + 10);
                    wav.Rate = BitConverter.ToInt32(b, at + 12);
                    wav.Bits = BitConverter.ToInt16(b, at + 22);
                }
                else if (id == "data")
                {
                    wav.Samples = new short[size / 2];
                    Buffer.BlockCopy(b, at + 8, wav.Samples, 0, size);
                }
                at += 8 + size + (size & 1);
            }
            if (wav.Samples == null || wav.Format != 1 || wav.Bits != 16)
                throw new CaseFailure($"{path}: not 16-bit PCM");
            return wav;
        }
    }

    static class Files
    {
        public static string Sha256(byte[] data) =>
            Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

        public static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        public static Dictionary<string, byte[]> Snapshot(string folder) =>
            Directory.GetFiles(folder).ToDictionary(Path.GetFileName, File.ReadAllBytes);
    }
}
