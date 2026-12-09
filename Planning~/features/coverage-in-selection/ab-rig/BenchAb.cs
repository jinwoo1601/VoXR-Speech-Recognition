// ============================================================================
// Purpose:  The paired A/B: cases.json, a run's scored clips as data, written by every --bench run and read back; McNemar's exact two-sided p, nearest-rank percentiles, the three guardrails and the verdict; the determinism check; and --bench ab, which reads every run bench-ab.sh lists in its runs file and writes ab-report.md per condition and per voice, never pooled
// Layer:    Planning.AbRig
// Owns:     BenchAb (internal static class), BenchAb.Stages, BenchAb.Block (internal readonly record structs), BenchAb.Paced, BenchAb.Clip, BenchAb.RunHeader, BenchAb.Flips, BenchAb.FalseFires, BenchAb.CommandP90, BenchAb.Summary (internal sealed records)
// Depends:  BenchConditions, BenchReport, JoinedInput
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AbRig
{
    static class BenchAb
    {
        internal const int MinDiscordant = 6;
        const double Alpha = 0.05;
        internal const string TooFew = "too few discordant cases to test (n < 6)";
        const string CleanRun = "no negative set in a clean run";

        internal readonly record struct Stages(double? FirstPartial, double? Final, double? Command)
        {
            internal double? this[int k] =>
                k == 0 ? FirstPartial
                : k == 1 ? Final
                : Command;
        }

        static readonly (string Key, string Label)[] StageNames =
        {
            ("firstPartial", "first partial"),
            ("final", "final = endpoint"),
            ("command", "command event"),
        };

        internal sealed record Paced(Stages Wall, Stages Compute, double? Rtf);

        static readonly string[] NegativeCategories =
        {
            BenchConditions.OutOfSet,
            BenchConditions.NearMiss,
            BenchConditions.NoiseOnly,
            BenchConditions.GameAudioOnly,
        };

        internal sealed record Clip(
            string Condition,
            string Voice,
            string Case,
            string Source,
            string Category,
            string Class,
            BenchReport.Fire[] Fired,
            Stages Audio,
            Paced Paced
        )
        {
            internal int Fires => Fired.Length;
            internal bool Negative => Array.IndexOf(NegativeCategories, Category) >= 0;
            internal bool Correct => Class == "correct-fire" || Class == "correct-no-fire";
            internal Block Block => new Block(Condition, Voice);
        }

        internal readonly record struct Block(string Condition, string Voice)
        {
            public override string ToString() =>
                "condition " + Condition + ", " + (Voice == null ? "TTS fixtures" : "voice " + Voice);
        }

        internal sealed record RunHeader(
            string[] StagedFrom,
            string Profile,
            string Mode,
            double Gain,
            string Libvosk,
            string ModelConfSha12,
            string[] Grammar,
            double TickRate,
            KeyValuePair<string, string>[] Settings,
            bool Paced,
            long? Pace,
            string Condition,
            string Seed,
            string[] Voices,
            string VoicesStatus,
            bool NegativeSet
        );

        internal static void WriteCases(string path, RunHeader run, List<Clip> clips)
        {
            using FileStream stream = File.Create(path);
            using var w = new Utf8JsonWriter(
                stream,
                new JsonWriterOptions
                {
                    Indented = true,
                    NewLine = "\n",
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                }
            );
            w.WriteStartObject();
            w.WriteStartObject("run");
            Strings(w, "stagedFrom", run.StagedFrom);
            w.WriteString("profile", run.Profile);
            w.WriteString("mode", run.Mode);
            w.WriteNumber("gain", run.Gain);
            w.WriteString("libvosk", run.Libvosk);
            w.WriteString("modelConfSha12", run.ModelConfSha12);
            Strings(w, "grammar", run.Grammar);
            w.WriteNumber("tickRate", run.TickRate);
            w.WriteStartObject("settings");
            foreach (KeyValuePair<string, string> field in run.Settings)
                w.WriteString(field.Key, field.Value);
            w.WriteEndObject();
            w.WriteBoolean("paced", run.Paced);
            Number(w, "pace", run.Pace);
            w.WriteString("condition", run.Condition);
            w.WriteString("seed", run.Seed);
            Strings(w, "voices", run.Voices);
            w.WriteString("voicesStatus", run.VoicesStatus);
            w.WriteBoolean("negativeSet", run.NegativeSet);
            w.WriteEndObject();
            w.WriteStartArray("cases");
            foreach (Clip c in clips)
            {
                w.WriteStartObject();
                w.WriteString("condition", c.Condition);
                w.WriteString("voice", c.Voice);
                w.WriteString("case", c.Case);
                w.WriteString("source", c.Source);
                w.WriteString("category", c.Category);
                w.WriteBoolean("negative", c.Negative);
                w.WriteString("class", c.Class);
                w.WriteBoolean("correct", c.Correct);
                w.WriteNumber("fires", c.Fires);
                w.WriteStartArray("fired");
                foreach (BenchReport.Fire f in c.Fired)
                {
                    w.WriteStartObject();
                    w.WriteString("intent", f.Intent);
                    w.WriteStartArray("slots");
                    foreach (KeyValuePair<string, string> s in f.Slots)
                    {
                        w.WriteStartObject();
                        w.WriteString("name", s.Key);
                        w.WriteString("value", s.Value);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                StagesOf(w, "audio", c.Audio);
                if (run.Paced)
                {
                    if (c.Paced == null)
                    {
                        w.WriteNull("wall");
                        w.WriteNull("compute");
                        w.WriteNull("rtf");
                    }
                    else
                    {
                        StagesOf(w, "wall", c.Paced.Wall);
                        StagesOf(w, "compute", c.Paced.Compute);
                        Number(w, "rtf", c.Paced.Rtf);
                    }
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }

        static void Strings(Utf8JsonWriter w, string key, string[] values)
        {
            if (values == null)
            {
                w.WriteNull(key);
                return;
            }
            w.WriteStartArray(key);
            foreach (string v in values)
                w.WriteStringValue(v);
            w.WriteEndArray();
        }

        static void Number(Utf8JsonWriter w, string key, double? v)
        {
            if (v.HasValue)
                w.WriteNumber(key, v.Value);
            else
                w.WriteNull(key);
        }

        static void StagesOf(Utf8JsonWriter w, string key, Stages s)
        {
            w.WriteStartObject(key);
            for (int k = 0; k < StageNames.Length; k++)
                Number(w, StageNames[k].Key, s[k]);
            w.WriteEndObject();
        }

        internal static (RunHeader Run, List<Clip> Clips) ReadCases(string path)
        {
            if (!File.Exists(path))
                throw new JoinedInput.Stop(2, "ab: " + path + ": no such file: no comparison");
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
                JsonElement r = doc.RootElement.GetProperty("run");
                var settings = new List<KeyValuePair<string, string>>();
                foreach (JsonProperty p in r.GetProperty("settings").EnumerateObject())
                    settings.Add(new KeyValuePair<string, string>(p.Name, p.Value.GetString()));
                var run = new RunHeader(
                    StringsOf(r.GetProperty("stagedFrom")),
                    r.GetProperty("profile").GetString(),
                    r.GetProperty("mode").GetString(),
                    r.GetProperty("gain").GetDouble(),
                    r.GetProperty("libvosk").GetString(),
                    r.GetProperty("modelConfSha12").GetString(),
                    StringsOf(r.GetProperty("grammar")),
                    r.GetProperty("tickRate").GetDouble(),
                    settings.ToArray(),
                    r.GetProperty("paced").GetBoolean(),
                    NumberOf(r.GetProperty("pace")) is double pace ? (long)pace : null,
                    r.GetProperty("condition").GetString(),
                    r.GetProperty("seed").GetString(),
                    StringsOf(r.GetProperty("voices")),
                    r.GetProperty("voicesStatus").GetString(),
                    r.GetProperty("negativeSet").GetBoolean()
                );
                var clips = new List<Clip>();
                foreach (JsonElement c in doc.RootElement.GetProperty("cases").EnumerateArray())
                {
                    Paced paced = null;
                    if (
                        run.Paced
                        && c.GetProperty("wall").ValueKind != JsonValueKind.Null
                    )
                        paced = new Paced(
                            StagesFrom(c.GetProperty("wall")),
                            StagesFrom(c.GetProperty("compute")),
                            NumberOf(c.GetProperty("rtf"))
                        );
                    var clip = new Clip(
                        c.GetProperty("condition").GetString(),
                        c.GetProperty("voice").GetString(),
                        c.GetProperty("case").GetString(),
                        c.GetProperty("source").GetString(),
                        c.GetProperty("category").GetString(),
                        c.GetProperty("class").GetString(),
                        FiredFrom(c.GetProperty("fired")),
                        StagesFrom(c.GetProperty("audio")),
                        paced
                    );
                    if (
                        clip.Negative != c.GetProperty("negative").GetBoolean()
                        || clip.Correct != c.GetProperty("correct").GetBoolean()
                    )
                        throw new FormatException(
                            "case \"" + clip.Case + "\": `negative` or `correct` disagrees with its category or class"
                        );
                    int fires = c.GetProperty("fires").GetInt32();
                    if (fires != clip.Fires)
                        throw new FormatException(
                            "case \""
                                + clip.Case
                                + "\": `fires` "
                                + Int(fires)
                                + " disagrees with `fired`'s "
                                + Int(clip.Fires)
                        );
                    clips.Add(clip);
                }
                return (run, clips);
            }
            catch (Exception e)
                when (e is JsonException
                    || e is KeyNotFoundException
                    || e is InvalidOperationException
                    || e is FormatException
                )
            {
                throw new JoinedInput.Stop(
                    2,
                    "ab: " + path + ": " + e.GetType().Name + ": " + e.Message + ": no comparison"
                );
            }
        }

        static string[] StringsOf(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Null)
                return null;
            var values = new List<string>();
            foreach (JsonElement v in e.EnumerateArray())
                values.Add(v.GetString());
            return values.ToArray();
        }

        static double? NumberOf(JsonElement e) =>
            e.ValueKind == JsonValueKind.Null ? null : e.GetDouble();

        static BenchReport.Fire[] FiredFrom(JsonElement e)
        {
            var fired = new List<BenchReport.Fire>();
            foreach (JsonElement f in e.EnumerateArray())
            {
                var slots = new List<KeyValuePair<string, string>>();
                foreach (JsonElement s in f.GetProperty("slots").EnumerateArray())
                    slots.Add(
                        new KeyValuePair<string, string>(
                            s.GetProperty("name").GetString(),
                            s.GetProperty("value").GetString()
                        )
                    );
                fired.Add(new BenchReport.Fire(f.GetProperty("intent").GetString(), slots.ToArray()));
            }
            return fired.ToArray();
        }

        static Stages StagesFrom(JsonElement e) =>
            new Stages(
                NumberOf(e.GetProperty(StageNames[0].Key)),
                NumberOf(e.GetProperty(StageNames[1].Key)),
                NumberOf(e.GetProperty(StageNames[2].Key))
            );

        internal static double McNemar(int b, int c)
        {
            int n = b + c;
            var sum = BigInteger.Zero;
            var term = BigInteger.One;
            for (int i = 0; i <= Math.Min(b, c); i++)
            {
                sum += term;
                term = term * (n - i) / (i + 1);
            }
            BigInteger twice = 2 * sum;
            int shift = Math.Max(0, (int)twice.GetBitLength() - 62);
            return Math.Min(1.0, Math.ScaleB((double)(twice >> shift), shift - n));
        }

        internal static double? NearestRank(List<double> sorted, int percent) =>
            sorted.Count == 0
                ? null
                : sorted[Math.Max(1, (percent * sorted.Count + 99) / 100) - 1];

        internal static (double? P50, double? P90, double? P99, int N) Percentiles(
            IEnumerable<double> values
        )
        {
            var sorted = new List<double>(values);
            sorted.Sort();
            return (
                NearestRank(sorted, 50),
                NearestRank(sorted, 90),
                NearestRank(sorted, 99),
                sorted.Count
            );
        }

        static string R(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        static string Int(long v) => v.ToString(CultureInfo.InvariantCulture);

        static string Seconds(double? v) => v.HasValue ? BenchReport.Shown(v.Value) : "none";

        static string Factor(double? v) =>
            v.HasValue ? v.Value.ToString("F4", CultureInfo.InvariantCulture) : "none";

        internal sealed record Flips(int Cases, int CorrectA, int CorrectB, int B, int C)
        {
            internal double? P => B + C < MinDiscordant ? null : McNemar(B, C);
            internal bool Significant => P < Alpha;
            internal bool Regressed => Significant && B > C;
            internal bool Opposite => Significant && C > B;

            internal string Text =>
                "b = "
                + Int(B)
                + ", c = "
                + Int(C)
                + ", n = "
                + Int(B + C)
                + " discordant of "
                + Int(Cases)
                + " cases"
                + (P is double p ? ", p = " + R(p) : ": " + TooFew);
        }

        internal sealed record FalseFires(int A, int B, int Cases, string Unmeasured)
        {
            internal string Text =>
                Unmeasured != null
                    ? "not measured (" + Unmeasured + ")"
                    : "A fires "
                        + Count(A)
                        + ", B fires "
                        + Count(B)
                        + " (n = "
                        + Int(Cases)
                        + " negative cases each)";

            // adr-0007: zero on the stand-in set reads as a set too easy, not as zero.
            static string Count(int fires) => fires == 0 ? "0 — set too easy" : Int(fires);
        }

        internal sealed record CommandP90(double? A, double? B, int N)
        {
            internal string Text =>
                N == 0
                    ? "not measured (no case fires in both arms)"
                    : "A "
                        + Seconds(A)
                        + " s, B "
                        + Seconds(B)
                        + " s (n = "
                        + Int(N)
                        + " cases firing in both arms)";
        }

        internal sealed record Summary(Block Block, Flips Flips, FalseFires Fires, CommandP90 Command);

        enum Reading
        {
            Clear,
            Flag,
            NotMeasured,
        }

        static readonly (string Name, Func<Summary, (Reading Reading, string Detail)> Check)[] Guardrails =
        {
            (
                "(a) McNemar, B wrong where A is right",
                s => (s.Flips.Regressed ? Reading.Flag : Reading.Clear, s.Flips.Text)
            ),
            (
                "(b) false fires on the negative set, B more than A",
                s =>
                    s.Fires.Unmeasured != null ? (Reading.NotMeasured, s.Fires.Text)
                    : s.Fires.B > s.Fires.A ? (Reading.Flag, s.Fires.Text)
                    : (Reading.Clear, s.Fires.Text)
            ),
            (
                "(c) p90 audio-time command event, B later than A",
                s =>
                    s.Command.N == 0 ? (Reading.NotMeasured, s.Command.Text)
                    : s.Command.B > s.Command.A ? (Reading.Flag, s.Command.Text)
                    : (Reading.Clear, s.Command.Text)
            ),
        };

        static string Shown(Reading r) =>
            r == Reading.Flag ? "STOP"
            : r == Reading.Clear ? "clear"
            : "not measured";

        internal static List<string> Verdict(List<Summary> blocks)
        {
            var reasons = new List<string>();
            var notes = new List<string>();
            foreach (Summary s in blocks)
            {
                foreach (var (name, check) in Guardrails)
                {
                    (Reading reading, string detail) = check(s);
                    if (reading == Reading.Flag)
                        reasons.Add(name + " (" + s.Block + "): " + detail);
                }
                if (s.Flips.Opposite)
                    notes.Add(
                        "note: in "
                            + s.Block
                            + ", c > b with p < 0.05 ("
                            + s.Flips.Text
                            + "); the flips are shown in that block below, and a TTS result never proves a gain (adr-0008)"
                    );
            }
            var lines = new List<string>
            {
                reasons.Count == 0
                    ? "verdict: no regression found"
                    : "verdict: STOP — " + string.Join("; ", reasons),
            };
            lines.AddRange(notes);
            return lines;
        }

        static readonly (string Flag, string Default)[] ArmFlags =
        {
            ("--ref", "WORKTREE"),
            ("--buffer", "none (the recogniser's own)"),
            ("--window", "none (the recogniser's own)"),
            ("--profile", "Automatic"),
            ("--mode", "Continuous"),
            ("--gain", "none (the pin's)"),
            ("--pin", "NativeBridge~/harness/expectations.json"),
        };

        static readonly (string Option, string Name)[] Inputs =
        {
            ("--grammar-path", "Grammar file"),
            ("--manifest", "Manifest"),
            ("--negatives", "Negatives"),
            ("--fixtures", "Fixtures"),
            ("--fixtures-root", "Fixtures root"),
        };

        static readonly string[] ValueOptions =
        {
            "--out",
            "--runs",
            "--a",
            "--b",
            "--repeats",
            "--condition",
            "--seed",
            "--voices",
            "--audio-root",
            // bench-ab.sh's --grammar: the rig reads a bare --grammar anywhere as its print mode.
            "--grammar-path",
            "--manifest",
            "--negatives",
            "--fixtures",
            "--fixtures-root",
        };

        const string Usage =
            "usage: --bench ab --out <dir> --runs <runs.tsv> --a <arm flags> --b <arm flags> --repeats <n> [--paced] [--condition <name> --seed <n>] [--voices <list>] [--audio-root <dir>] [--grammar-path <json>] [--manifest <json>] [--negatives <json>] [--fixtures <dir>] [--fixtures-root <dir>]";

        sealed record RunRow(string Arm, int Repeat, string Start, int Exit);

        sealed class Arm
        {
            internal string Name;
            internal string Flags;
            internal string[] Resolved;
            internal readonly List<(RunHeader Run, List<Clip> Clips)> Repeats =
                new List<(RunHeader Run, List<Clip> Clips)>();
        }

        internal static int Run(string[] args)
        {
            var o = new Dictionary<string, string>(StringComparer.Ordinal);
            bool paced = false;
            for (int i = 2; i < args.Length; )
            {
                if (args[i] == "--paced" && !paced)
                {
                    paced = true;
                    i++;
                    continue;
                }
                if (
                    Array.IndexOf(ValueOptions, args[i]) < 0
                    || i + 1 >= args.Length
                    || o.ContainsKey(args[i])
                )
                    throw new JoinedInput.Stop(2, Usage);
                o.Add(args[i], args[i + 1]);
                i += 2;
            }
            foreach (string required in new[] { "--out", "--runs", "--a", "--b", "--repeats" })
                if (!o.ContainsKey(required))
                    throw new JoinedInput.Stop(2, Usage);
            if (
                !int.TryParse(
                    o["--repeats"],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int repeats
                )
                || repeats < 1
            )
                throw new JoinedInput.Stop(2, "ab: --repeats must be a positive integer: " + o["--repeats"]);
            string outDir = o["--out"];
            string reportPath = Path.Combine(outDir, "ab-report.md");
            if (File.Exists(reportPath))
                File.Delete(reportPath);

            List<RunRow> order = ReadRuns(o["--runs"], repeats);
            var arms = new[]
            {
                new Arm { Name = "A", Flags = o["--a"], Resolved = Resolve("A", o["--a"]) },
                new Arm { Name = "B", Flags = o["--b"], Resolved = Resolve("B", o["--b"]) },
            };
            foreach (Arm arm in arms)
                for (int k = 1; k <= repeats; k++)
                    arm.Repeats.Add(
                        ReadCases(Path.Combine(outDir, arm.Name + "-r" + Int(k), "cases.json"))
                    );
            foreach (Arm arm in arms)
                Determinism(arm.Name, arm.Repeats.ConvertAll(x => x.Clips));
            Paired(arms[0].Repeats[0].Clips, arms[1].Repeats[0].Clips);

            string text = Report(o, paced, repeats, order, arms[0], arms[1]);
            BenchReport.Write(reportPath, text);
            return 0;
        }

        static List<RunRow> ReadRuns(string path, int repeats)
        {
            if (!File.Exists(path))
                throw new JoinedInput.Stop(2, "ab: " + path + ": no such file: no comparison");
            string[] lines = JoinedInput.SplitLines(File.ReadAllText(path));
            var rows = new List<RunRow>();
            var seen = new HashSet<(string, int)>();
            for (int i = 0; i < lines.Length; i++)
            {
                string[] f = lines[i].Split('\t');
                if (i == 0 && lines[i] == "arm\trepeat\tstart\texit")
                    continue;
                if (
                    f.Length != 4
                    || (f[0] != "A" && f[0] != "B")
                    || !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out int k)
                    || k < 1
                    || k > repeats
                    || !int.TryParse(f[3], NumberStyles.None, CultureInfo.InvariantCulture, out int exit)
                    || !seen.Add((f[0], k))
                )
                    throw new JoinedInput.Stop(
                        2,
                        "ab: " + path + ":" + Int(i + 1) + ": not a run line (arm, repeat, start, exit): " + lines[i]
                    );
                if (exit != 0)
                    throw new JoinedInput.Stop(
                        2,
                        "ab: " + path + ": arm " + f[0] + ", repeat " + f[1] + " exited " + f[3] + ": no comparison"
                    );
                rows.Add(new RunRow(f[0], k, f[2], exit));
            }
            if (rows.Count != 2 * repeats)
                throw new JoinedInput.Stop(
                    2,
                    "ab: " + path + ": " + Int(rows.Count) + " runs listed, " + Int(2 * repeats) + " expected for " + Int(repeats) + " repeats: no comparison"
                );
            return rows;
        }

        static string[] Resolve(string arm, string flags)
        {
            var resolved = new string[ArmFlags.Length];
            string[] words = flags.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i += 2)
            {
                int at = Array.FindIndex(ArmFlags, f => f.Flag == words[i]);
                if (at < 0 || i + 1 >= words.Length || resolved[at] != null)
                    throw new JoinedInput.Stop(
                        2,
                        "ab: arm " + arm + ": not a list of arm flags, each once with its value: " + flags
                    );
                resolved[at] = words[i + 1];
            }
            for (int k = 0; k < resolved.Length; k++)
                resolved[k] ??= ArmFlags[k].Default;
            return resolved;
        }

        static (Block Block, string Case) Key(Clip c) => (c.Block, c.Case);

        static Dictionary<(Block Block, string Case), Clip> Keyed(List<Clip> clips, string where)
        {
            var byKey = new Dictionary<(Block Block, string Case), Clip>();
            foreach (Clip c in clips)
                if (!byKey.TryAdd(Key(c), c))
                    throw new JoinedInput.Stop(
                        2,
                        "ab: " + where + ": case \"" + c.Case + "\" twice in " + c.Block + ": no comparison"
                    );
            return byKey;
        }

        internal static void Determinism(string arm, List<List<Clip>> repeats)
        {
            Dictionary<(Block Block, string Case), Clip> first = Keyed(repeats[0], "arm " + arm + ", repeat 1");
            for (int k = 1; k < repeats.Count; k++)
            {
                string at = "arm " + arm + ", repeat " + Int(k + 1);
                Dictionary<(Block Block, string Case), Clip> later = Keyed(repeats[k], at);
                foreach (Clip c in repeats[k])
                {
                    string why = !first.TryGetValue(Key(c), out Clip f) ? "not in repeat 1"
                        : f.Class != c.Class ? "class " + c.Class + ", repeat 1's " + f.Class
                        : f.Fires != c.Fires ? "fires " + Int(c.Fires) + ", repeat 1's " + Int(f.Fires)
                        : f.Audio != c.Audio ? "audio-time stamps " + Shown(c.Audio) + ", repeat 1's " + Shown(f.Audio)
                        : null;
                    if (why != null)
                        throw Undetermined(at, c, why);
                }
                foreach (Clip f in repeats[0])
                    if (!later.ContainsKey(Key(f)))
                        throw Undetermined(at, f, "missing, though in repeat 1");
            }
        }

        static JoinedInput.Stop Undetermined(string at, Clip c, string why) =>
            new JoinedInput.Stop(
                4,
                "ab: determinism: " + at + ", case \"" + c.Case + "\" (" + c.Block + "): " + why,
                "ab: fast mode is deterministic (design §3), so a repeat that differs is a broken run: no comparison, no ab-report.md"
            );

        static string Shown(Stages s) =>
            Seconds(s.FirstPartial) + " / " + Seconds(s.Final) + " / " + Seconds(s.Command);

        static void Paired(List<Clip> a, List<Clip> b)
        {
            Dictionary<(Block Block, string Case), Clip> ka = Keyed(a, "arm A, repeat 1");
            Dictionary<(Block Block, string Case), Clip> kb = Keyed(b, "arm B, repeat 1");
            var onlyA = new List<string>();
            var onlyB = new List<string>();
            foreach (var k in ka.Keys)
                if (!kb.ContainsKey(k))
                    onlyA.Add(k.Case + " (" + k.Block + ")");
            foreach (var k in kb.Keys)
                if (!ka.ContainsKey(k))
                    onlyB.Add(k.Case + " (" + k.Block + ")");
            if (onlyA.Count > 0 || onlyB.Count > 0)
                throw new JoinedInput.Stop(
                    2,
                    "ab: arms A and B scored different clips: only in A ["
                        + string.Join(", ", onlyA)
                        + "], only in B ["
                        + string.Join(", ", onlyB)
                        + "]: no comparison"
                );
        }

        sealed class Markdown
        {
            readonly StringBuilder sb = new StringBuilder();

            internal void Line(string text) => sb.Append(text).Append('\n');

            internal void Table(string[] header, List<string[]> rows)
            {
                Line("| " + string.Join(" | ", header) + " |");
                Line("|" + string.Concat(Array.ConvertAll(header, _ => "---|")));
                foreach (string[] row in rows)
                    Line("| " + string.Join(" | ", row) + " |");
            }

            public override string ToString() => sb.ToString();
        }

        sealed class Side
        {
            internal readonly List<Clip> First = new List<Clip>();
            internal readonly List<List<Clip>> Repeats = new List<List<Clip>>();
        }

        static Dictionary<Block, Side> Sides(Arm arm, List<Block> order)
        {
            var sides = new Dictionary<Block, Side>();
            foreach (Clip c in arm.Repeats[0].Clips)
                if (sides.TryAdd(c.Block, new Side()))
                    order?.Add(c.Block);
            for (int k = 0; k < arm.Repeats.Count; k++)
            {
                foreach (Side s in sides.Values)
                    s.Repeats.Add(new List<Clip>());
                foreach (Clip c in arm.Repeats[k].Clips)
                {
                    Side side = sides[c.Block];
                    if (k == 0)
                        side.First.Add(c);
                    side.Repeats[k].Add(c);
                }
            }
            return sides;
        }

        static List<(Clip A, Clip B)> Pairs(Side a, Side b)
        {
            var bByCase = new Dictionary<string, Clip>(StringComparer.Ordinal);
            foreach (Clip c in b.First)
                bByCase.Add(c.Case, c);
            return a.First.ConvertAll(x => (x, bByCase[x.Case]));
        }

        static Summary Summarize(Block block, bool negativeSet, List<(Clip A, Clip B)> pairs)
        {
            int cases = 0,
                correctA = 0,
                correctB = 0,
                flipsB = 0,
                flipsC = 0,
                firesA = 0,
                firesB = 0,
                negatives = 0;
            var commandA = new List<double>();
            var commandB = new List<double>();
            foreach ((Clip x, Clip y) in pairs)
            {
                if (x.Negative)
                {
                    negatives++;
                    firesA += x.Fires;
                    firesB += y.Fires;
                    continue;
                }
                cases++;
                correctA += x.Correct ? 1 : 0;
                correctB += y.Correct ? 1 : 0;
                flipsB += x.Correct && !y.Correct ? 1 : 0;
                flipsC += !x.Correct && y.Correct ? 1 : 0;
                if (x.Audio.Command.HasValue && y.Audio.Command.HasValue)
                {
                    commandA.Add(x.Audio.Command.Value);
                    commandB.Add(y.Audio.Command.Value);
                }
            }
            string unmeasured =
                !negativeSet ? CleanRun
                : negatives == 0 ? "no negative clips in this block"
                : null;
            return new Summary(
                block,
                new Flips(cases, correctA, correctB, flipsB, flipsC),
                new FalseFires(firesA, firesB, negatives, unmeasured),
                new CommandP90(
                    Percentiles(commandA).P90,
                    Percentiles(commandB).P90,
                    commandA.Count
                )
            );
        }

        static string Report(
            Dictionary<string, string> o,
            bool paced,
            int repeats,
            List<RunRow> order,
            Arm a,
            Arm b
        )
        {
            var md = new Markdown();
            RunHeader ra = a.Repeats[0].Run;
            RunHeader rb = b.Repeats[0].Run;

            md.Line("# Bench A/B report — " + (paced ? "paced" : "fast") + " replay");
            md.Line("");
            md.Line(
                "**TTS-only, provisional:** it can stop a change as a regression, never proves a gain, never ranks decoders (adr-0008); latency and accuracy stand side by side, never one score."
            );
            md.Line("");
            md.Line("## Configuration");
            md.Line("");
            md.Line("- Arm A: " + ArmText(a.Flags));
            md.Line("- Arm B: " + ArmText(b.Flags));

            var fields = new List<(string Field, string A, string B)>();
            for (int k = 0; k < ArmFlags.Length; k++)
                fields.Add((ArmFlags[k].Flag.Substring(2), a.Resolved[k], b.Resolved[k]));
            foreach (var (field, get) in Recorded)
                fields.Add((field, get(ra), get(rb)));
            var differing = fields.FindAll(f => f.A != f.B).ConvertAll(f => f.Field);
            md.Line(
                "- Differing fields: "
                    + (differing.Count == 0 ? "A and B identical (A/A run)" : string.Join(", ", differing))
            );
            md.Line(
                "- Mode: "
                    + (paced ? "paced" : "fast")
                    + ", "
                    + Int(repeats)
                    + (repeats == 1 ? " repeat" : " repeats")
                    + "; repeat k runs A then B for odd k, B then A for even k, on one machine in one session"
            );
            md.Line(
                "- Seed: "
                    + (o.TryGetValue("--seed", out string seed) ? seed : "none — clean renders, no condition applied")
            );
            md.Line("- Condition: " + (o.TryGetValue("--condition", out string condition) ? condition : "none"));
            md.Line("- Voices: " + (o.TryGetValue("--voices", out string voices) ? voices : "none"));
            if (ra.VoicesStatus != null)
                md.Line("- " + ra.VoicesStatus);
            if (rb.VoicesStatus != null && rb.VoicesStatus != ra.VoicesStatus)
                md.Line("- Arm B: " + rb.VoicesStatus);
            md.Line(
                "- Audio root: "
                    + (o.TryGetValue("--audio-root", out string root) ? root : "bench.sh's default")
            );
            foreach (var (option, name) in Inputs)
                md.Line("- " + name + ": " + (o.TryGetValue(option, out string given) ? given : "bench.sh's default"));
            md.Line("- Machine: " + Machine());
            md.Line(
                "- Labels: TTS-only; provisional; can stop a change as a regression, never proves a gain, never ranks decoders (adr-0008); the compute part is desktop-only; wall numbers are never comparable across machines"
            );
            md.Line(
                "- Percentiles: nearest-rank — of n sorted values, the p-th percentile is the value at rank ⌈p·n/100⌉, no interpolation; no mean is given anywhere"
            );
            md.Line(
                "- Accuracy: per case, correct is correct-fire (the right intent and slots) or correct-no-fire; McNemar over a block's non-negative cases, b = A correct and B wrong, c = A wrong and B correct, exact binomial two-sided p; below "
                    + Int(MinDiscordant)
                    + " discordant cases, no test"
            );
            md.Line(
                "- Stop rule: STOP when in any block (a) b > c with at least "
                    + Int(MinDiscordant)
                    + " discordant cases and p < 0.05, (b) B has more false fires on the negative set than A, or (c) B's p90 audio-time command-event latency, over the cases firing in both arms, is higher than A's; the compute part takes no flag; the A/B exits 0 whichever verdict"
            );
            md.Line(
                "- Blocks: one per condition and voice, never pooled; fast-mode figures are repeat 1's, every later repeat checked equal to it"
            );
            md.Line("");
            var config = new List<string[]>();
            foreach (var (field, va, vb) in fields)
                config.Add(new[] { field, va, vb, va == vb ? "-" : "differs" });
            md.Table(new[] { "Field", "A", "B", "A vs B" }, config);

            md.Line("");
            md.Line("## Run order");
            md.Line("");
            md.Table(
                new[] { "Arm", "Repeat", "Start (UTC)", "Exit" },
                order.ConvertAll(r => new[] { r.Arm, Int(r.Repeat), r.Start, Int(r.Exit) })
            );

            var blocks = new List<Block>();
            Dictionary<Block, Side> sidesA = Sides(a, blocks);
            Dictionary<Block, Side> sidesB = Sides(b, null);
            List<List<(Clip A, Clip B)>> paired = blocks.ConvertAll(k => Pairs(sidesA[k], sidesB[k]));
            var summaries = new List<Summary>();
            for (int i = 0; i < blocks.Count; i++)
                summaries.Add(Summarize(blocks[i], ra.NegativeSet, paired[i]));

            md.Line("");
            md.Line("## Verdict");
            foreach (string v in Verdict(summaries))
            {
                md.Line("");
                md.Line(v);
            }

            for (int i = 0; i < blocks.Count; i++)
                BlockSection(md, summaries[i], paired[i], sidesA[blocks[i]], sidesB[blocks[i]], paced);
            return md.ToString();
        }

        static readonly (string Field, Func<RunHeader, string> Get)[] Recorded =
        {
            ("staged from", r => string.Join("; ", Array.ConvertAll(r.StagedFrom, s => "`" + s + "`"))),
            (
                "recogniser settings",
                r =>
                    "tick rate "
                    + R(r.TickRate)
                    + " Hz: "
                    + string.Join(", ", Array.ConvertAll(r.Settings, f => f.Key + " = " + f.Value))
            ),
            ("libvosk", r => r.Libvosk),
            ("modelConf", r => r.ModelConfSha12 == null ? "not recorded" : "sha256 " + r.ModelConfSha12),
            ("gain, recorded", r => R(r.Gain)),
        };

        static string ArmText(string flags) =>
            flags.Trim().Length == 0 ? "none given — bench.sh's defaults" : "`" + flags.Trim() + "`";

        static string Machine() =>
            Environment.MachineName
            + "; processor "
            + (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "not reported")
            + ", "
            + Int(Environment.ProcessorCount)
            + " logical processors; "
            + RuntimeInformation.OSDescription
            + " ("
            + RuntimeInformation.OSArchitecture
            + ")";

        static void BlockSection(
            Markdown md,
            Summary s,
            List<(Clip A, Clip B)> pairs,
            Side a,
            Side b,
            bool paced
        )
        {
            md.Line("");
            md.Line("## Block: " + s.Block);
            md.Line("");
            md.Line("### Guardrails");
            md.Line("");
            var guards = new List<string[]>();
            foreach (var (name, check) in Guardrails)
            {
                (Reading reading, string detail) = check(s);
                guards.Add(new[] { name, detail, Shown(reading) });
            }
            md.Table(new[] { "Guardrail", "Reading", "Flag" }, guards);

            var flippedB = new List<string>();
            var flippedC = new List<string>();
            foreach ((Clip x, Clip y) in pairs)
            {
                if (x.Negative || x.Correct == y.Correct)
                    continue;
                (x.Correct ? flippedB : flippedC).Add(x.Case + " (" + x.Class + " → " + y.Class + ")");
            }
            md.Line("");
            md.Line("### Accuracy, paired");
            md.Line("");
            md.Line(
                "- Cases: "
                    + Int(s.Flips.Cases)
                    + " non-negative cases; A correct "
                    + Int(s.Flips.CorrectA)
                    + "/"
                    + Int(s.Flips.Cases)
                    + ", B correct "
                    + Int(s.Flips.CorrectB)
                    + "/"
                    + Int(s.Flips.Cases)
            );
            md.Line("- McNemar: " + s.Flips.Text);
            md.Line("- b flips (A correct, B wrong): " + (flippedB.Count == 0 ? "none" : string.Join(", ", flippedB)));
            md.Line("- c flips (A wrong, B correct): " + (flippedC.Count == 0 ? "none" : string.Join(", ", flippedC)));
            md.Line("- false fires: " + s.Fires.Text + "; on the negative set, first and extra, per arm, never netted (adr-0007)");

            md.Line("");
            md.Line("### Latency, audio time");
            md.Line("");
            md.Line(
                "Seconds from the end of the clip's last speech segment, signed, over the block's non-negative clips; fast mode, repeat 1; final = the clip's last non-empty final; nearest-rank; B − A is per clip, over the clips firing in both arms."
            );
            md.Line("");
            var latency = new List<string[]>();
            for (int k = 0; k < StageNames.Length; k++)
            {
                var va = new List<double>();
                var vb = new List<double>();
                var diff = new List<double>();
                foreach ((Clip x, Clip y) in pairs)
                {
                    if (x.Negative)
                        continue;
                    double? p = x.Audio[k];
                    double? q = y.Audio[k];
                    if (p.HasValue)
                        va.Add(p.Value);
                    if (q.HasValue)
                        vb.Add(q.Value);
                    if (
                        p.HasValue
                        && q.HasValue
                        && x.Audio.Command.HasValue
                        && y.Audio.Command.HasValue
                    )
                        diff.Add(q.Value - p.Value);
                }
                latency.Add(Row(StageNames[k].Label, "A", Percentiles(va), "clips"));
                latency.Add(Row(StageNames[k].Label, "B", Percentiles(vb), "clips"));
                latency.Add(Row(StageNames[k].Label, "B − A, paired", Percentiles(diff), "clips firing in both arms"));
            }
            md.Table(new[] { "Stage", "Series", "p50", "p90", "p99", "n" }, latency);

            if (!paced)
                return;
            md.Line("");
            md.Line("### Paced: wall and compute");
            md.Line("");
            md.Line(
                "**Desktop-only:** the wall offset, the compute part and the real-time factor measure this machine in this session; wall numbers are never comparable across machines; the compute part takes no flag. Over the block's non-negative paced clips × repeats; wall from the 20 ms pass's real-time schedule, compute = wall − audio (the command event's: paced − fast)."
            );
            md.Line("");
            var split = new List<string[]>();
            for (int k = 0; k < StageNames.Length; k++)
                foreach (var (part, get) in Parts)
                    foreach ((string arm, Side side) in new[] { ("A", a), ("B", b) })
                    {
                        var values = new List<double>();
                        foreach (List<Clip> repeat in side.Repeats)
                            foreach (Clip c in repeat)
                                if (!c.Negative && c.Paced != null && get(c.Paced)[k] is double v)
                                    values.Add(v);
                        split.Add(
                            Row(StageNames[k].Label + ", " + part, arm, Percentiles(values), "values over " + Int(side.Repeats.Count) + " repeats")
                        );
                    }
            foreach ((string arm, Side side) in new[] { ("A", a), ("B", b) })
            {
                var rtf = new List<double>();
                foreach (List<Clip> repeat in side.Repeats)
                    foreach (Clip c in repeat)
                        if (!c.Negative && c.Paced?.Rtf is double v)
                            rtf.Add(v);
                var p = Percentiles(rtf);
                split.Add(
                    new[]
                    {
                        "real-time factor",
                        arm,
                        Factor(p.P50),
                        Factor(p.P90),
                        Factor(p.P99),
                        Int(p.N) + " values over " + Int(side.Repeats.Count) + " repeats",
                    }
                );
            }
            md.Table(new[] { "Stage, part", "Arm", "p50", "p90", "p99", "n" }, split);

            md.Line("");
            md.Line("### Compute part's run-to-run spread");
            md.Line("");
            md.Line("Per arm and stage: each repeat's compute p50 over the block's non-negative paced clips, and their min–max across repeats.");
            md.Line("");
            var spread = new List<string[]>();
            for (int k = 0; k < StageNames.Length; k++)
                foreach ((string arm, Side side) in new[] { ("A", a), ("B", b) })
                {
                    var medians = new List<double>();
                    var shown = new List<string>();
                    foreach (List<Clip> repeat in side.Repeats)
                    {
                        var values = new List<double>();
                        foreach (Clip c in repeat)
                            if (!c.Negative && c.Paced != null && c.Paced.Compute[k] is double v)
                                values.Add(v);
                        var p = Percentiles(values);
                        shown.Add(Seconds(p.P50) + " (n=" + Int(p.N) + ")");
                        if (p.P50 is double m)
                            medians.Add(m);
                    }
                    medians.Sort();
                    spread.Add(
                        new[]
                        {
                            StageNames[k].Label,
                            arm,
                            string.Join(", ", shown),
                            medians.Count == 0 ? "none" : Seconds(medians[0]) + " – " + Seconds(medians[^1]),
                            Int(medians.Count) + " repeats with a value",
                        }
                    );
                }
            md.Table(new[] { "Stage", "Arm", "Each repeat's compute p50", "Min–max", "n" }, spread);
        }

        static readonly (string Part, Func<Paced, Stages> Get)[] Parts =
        {
            ("wall", p => p.Wall),
            ("compute", p => p.Compute),
        };

        static string[] Row(
            string stage,
            string series,
            (double? P50, double? P90, double? P99, int N) p,
            string unit
        ) =>
            new[]
            {
                stage,
                series,
                Seconds(p.P50),
                Seconds(p.P90),
                Seconds(p.P99),
                Int(p.N) + " " + unit,
            };
    }
}
