// ============================================================================
// Purpose:  The rig's --bench verbs: the hook set from a module initializer, verb dispatch, the metric toy checks (the A/B's statistics and stop rule among them), the speech-truth check, the fast, paced and conditioned runs, the matched-chunk check, the condition verbs' dispatch, paced under one condition, the voice verbs' dispatch, run's voice block, the cases.json every run writes beside its report, the ab verb's dispatch, run's --partial-probe flag (partial-probe.md beside the report) and the partial-check verb's dispatch
// Layer:    Planning.AbRig
// Owns:     Bench (internal static class), Bench.Prelude (internal sealed class)
// Depends:  Program, BenchAb, BenchConditions, BenchCurves, BenchMetrics, BenchPaced, BenchPartial, BenchReport, BenchVoices, Joined, JoinedInput, JoinedRecogniser, JoinedReport, JoinedScorer, VoxrSlotDefinition, VoxrCommandDefinition, VoxrWavReader
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using VoXR.Commands;

namespace AbRig
{
    static class Bench
    {
        internal static int failures;
        internal static int checks;
        static string reading;

        const int TruthFloor = 328;
        const int FrameTolerance = 960;
        const int TailSamples = 48000;

        internal sealed class Prelude
        {
            internal string[] StagedFrom;
            internal JoinedInput.Dump Dump;
            internal JoinedInput.Manifest Manifest;
            internal JoinedInput.Pin Pin;
            internal JsonElement Voice;
            internal long EndCases;
            internal long EndPassed;
        }

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register()
        {
            Program.BenchHook = Run;
        }
#pragma warning restore CA2255

        static int Run(
            string[] args,
            string grammarJson,
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands
        )
        {
            try
            {
                string verb = args[Array.IndexOf(args, "--bench") + 1];
                bool probe = Array.IndexOf(args, "--partial-probe") >= 0;
                if (probe)
                {
                    if (verb != "run")
                        throw new JoinedInput.Stop(2, "--partial-probe: only with --bench run");
                    args = Array.FindAll(args, a => a != "--partial-probe");
                }
                bool gated = Array.IndexOf(args, "--partial-words") >= 0;
                if (gated)
                {
                    if (!probe)
                        throw new JoinedInput.Stop(2, "--partial-words: only with --partial-probe");
                    args = Array.FindAll(args, a => a != "--partial-words");
                }
                if (verb == "partial-check")
                {
                    if (args.Length != 2)
                        throw new JoinedInput.Stop(2, "usage: --bench partial-check");
                    return BenchPartial.Check(slots, commands);
                }
                if (verb == "metrics-check")
                {
                    if (args.Length != 2)
                        throw new JoinedInput.Stop(2, "usage: --bench metrics-check");
                    return MetricsCheck(slots, commands);
                }
                if (verb == "truth-check")
                {
                    if (
                        args.Length != 6
                        || args[2] != "--manifest"
                        || args[4] != "--fixtures-root"
                    )
                        throw new JoinedInput.Stop(
                            2,
                            "usage: --bench truth-check --manifest <manifest.json> --fixtures-root <dir>"
                        );
                    return TruthCheck(JoinedInput.ReadManifest(args[3]), args[5]);
                }
                if (verb == "condition-check")
                {
                    if (args.Length == 2)
                        return BenchConditions.Check(null, null, slots, commands);
                    if (args.Length == 6 && args[2] == "--negatives" && args[4] == "--pin")
                        return BenchConditions.Check(args[3], args[5], slots, commands);
                    throw new JoinedInput.Stop(
                        2,
                        "usage: --bench condition-check [--negatives <manifest.json> --pin <expectations.json>]"
                    );
                }
                if (verb == "condition")
                {
                    if (
                        args.Length != 22
                        || args[2] != "--dump"
                        || args[4] != "--manifest"
                        || args[6] != "--pin"
                        || args[8] != "--fixtures-root"
                        || args[10] != "--harness-pin"
                        || args[12] != "--out"
                        || args[14] != "--condition"
                        || args[16] != "--seed"
                        || args[18] != "--negatives"
                        || args[20] != "--audio-root"
                    )
                        throw new JoinedInput.Stop(
                            2,
                            "usage: --bench condition --dump <dump.jsonl> --manifest <manifest.json> --pin <expectations.json> --fixtures-root <dir> --harness-pin <pin.json> --out <dir> --condition <name> --seed <n> --negatives <manifest.json> --audio-root <dir>"
                        );
                    return BenchConditions.Condition(
                        args[3],
                        args[5],
                        args[7],
                        args[9],
                        args[11],
                        args[13],
                        args[15],
                        args[17],
                        args[19],
                        args[21]
                    );
                }
                if (verb == "voice-check")
                {
                    if (args.Length != 2)
                        throw new JoinedInput.Stop(2, "usage: --bench voice-check");
                    return BenchVoices.Check();
                }
                if (verb == "ab")
                    return BenchAb.Run(args);
                if (verb == "voice")
                {
                    bool pauses = args[^1] == "--voice-pauses";
                    int given = pauses ? args.Length - 1 : args.Length;
                    bool crossed = given == 24 && args[20] == "--condition" && args[22] == "--seed";
                    if (pauses && crossed)
                        throw new JoinedInput.Stop(
                            2,
                            "voices: --voice-pauses with --condition: the pause cases are clean only, as in a conditioned run"
                        );
                    if (
                        (given != 20 && !crossed)
                        || args[2] != "--dump"
                        || args[4] != "--manifest"
                        || args[6] != "--pin"
                        || args[8] != "--fixtures-root"
                        || args[10] != "--harness-pin"
                        || args[12] != "--out"
                        || args[14] != "--voices"
                        || args[16] != "--negatives"
                        || args[18] != "--audio-root"
                    )
                        throw new JoinedInput.Stop(
                            2,
                            "usage: --bench voice --dump <dump.jsonl> --manifest <manifest.json> --pin <expectations.json> --fixtures-root <dir> --harness-pin <pin.json> --out <dir> --voices all|<id>[,<id>...] --negatives <manifest.json> --audio-root <dir> [--condition <name> --seed <n> | --voice-pauses]"
                        );
                    return BenchVoices.Voice(
                        args[3],
                        args[5],
                        args[7],
                        args[9],
                        args[11],
                        args[13],
                        args[15],
                        args[17],
                        args[19],
                        crossed ? args[21] : null,
                        crossed ? args[23] : null,
                        pauses
                    );
                }
                BenchVoices.Inputs voices = null;
                if (Array.IndexOf(args, "--voice-dump") >= 0)
                {
                    if (verb == "matched-check")
                        throw new JoinedInput.Stop(
                            2,
                            "matched-check: --voices with --paced: paced voices are refused (adr-0003)"
                        );
                    if (
                        args.Length < 26
                        || args[^12] != "--voice-dump"
                        || args[^10] != "--voice-manifest"
                        || args[^8] != "--voices-json"
                        || args[^6] != "--voice-conditions"
                        || args[^4] != "--voice-exit"
                        || (args[^3] != "0" && args[^3] != "1" && args[^3] != "none")
                        || args[^2] != "--voices"
                    )
                        throw new JoinedInput.Stop(
                            2,
                            "usage: --bench run <its arguments> [<the conditioned block>] --voice-dump <voice.jsonl> --voice-manifest <manifest.json> --voices-json <voices.json> --voice-conditions <conditions.json> --voice-exit 0|1|none --voices all|<id>[,<id>...]"
                        );
                    voices = new BenchVoices.Inputs
                    {
                        DumpPath = args[^11],
                        ManifestPath = args[^9],
                        VoicesPath = args[^7],
                        ConditionsPath = args[^5],
                        Exit = args[^3] == "none" ? null : int.Parse(args[^3]),
                        Named = BenchVoices.Pick(args[^1]),
                    };
                    args = args[..^12];
                }
                BenchCurves.Inputs curves = null;
                if (args.Length >= 26 && args[^12] == "--cond-dump")
                {
                    if (
                        args[^10] != "--cond-manifest"
                        || args[^8] != "--conditions"
                        || args[^6] != "--cond-exit"
                        || (args[^5] != "0" && args[^5] != "1")
                        || args[^4] != "--condition"
                        || args[^2] != "--seed"
                    )
                        throw new JoinedInput.Stop(
                            2,
                            "usage: --bench run|matched-check <its arguments> --cond-dump <cond.jsonl> --cond-manifest <manifest.json> --conditions <conditions.json> --cond-exit 0|1 --condition <name> --seed <n>"
                        );
                    ulong seed = BenchConditions.ParseSeed(args[^1]);
                    List<BenchConditions.Step> steps = BenchConditions.Steps(args[^3], true);
                    curves = new BenchCurves.Inputs
                    {
                        DumpPath = args[^11],
                        ManifestPath = args[^9],
                        ConditionsPath = args[^7],
                        Exit = int.Parse(args[^5]),
                        Condition = args[^3],
                        Seed = seed,
                        Steps = steps,
                    };
                    args = args[..^12];
                }
                if (verb == "matched-check")
                {
                    if (
                        args.Length != 14
                        || args[2] != "--dump"
                        || args[4] != "--manifest"
                        || args[6] != "--pin"
                        || args[8] != "--fixtures-root"
                        || args[10] != "--matched"
                        || args[12] != "--pace"
                        || !long.TryParse(
                            args[13],
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out long p
                        )
                        || p < 1
                        || p > 16384
                    )
                        throw new JoinedInput.Stop(
                            2,
                            "usage: --bench matched-check --dump <dump.jsonl> --manifest <manifest.json> --pin <expectations.json> --fixtures-root <dir> --matched <matched.jsonl> --pace <samples> [<the conditioned block>]"
                        );
                    if (curves != null && curves.Condition == "grid")
                        throw new JoinedInput.Stop(
                            2,
                            "matched-check: --condition grid with --paced: pacing the grid is refused (adr-0003); name one condition"
                        );
                    return MatchedCheck(args[3], args[5], args[7], args[9], args[11], p, curves);
                }
                long pace = 0;
                bool named =
                    (args.Length == 18 || args.Length == 28)
                    && args[14] == "--profile"
                    && args[16] == "--mode";
                int b = named ? 18 : 14;
                bool paced = args.Length == b + 10;
                if (
                    (args.Length != b && !paced)
                    || args[2] != "--dump"
                    || args[4] != "--manifest"
                    || args[6] != "--pin"
                    || args[8] != "--fixtures-root"
                    || args[10] != "--harness-exit"
                    || args[12] != "--report"
                    || (args[11] != "0" && args[11] != "1")
                    || (
                        paced
                        && (
                            args[b] != "--matched"
                            || args[b + 2] != "--matched-exit"
                            || args[b + 4] != "--paced"
                            || args[b + 6] != "--paced-exit"
                            || args[b + 8] != "--pace"
                            || (args[b + 3] != "0" && args[b + 3] != "1")
                            || (args[b + 7] != "0" && args[b + 7] != "1")
                            || !long.TryParse(
                                args[b + 9],
                                NumberStyles.None,
                                CultureInfo.InvariantCulture,
                                out pace
                            )
                            || pace < 1
                            || pace > 16384
                        )
                    )
                )
                    throw new JoinedInput.Stop(
                        2,
                        "usage: --bench run --dump <dump.jsonl> --manifest <manifest.json> --pin <expectations.json> --fixtures-root <dir> --harness-exit 0|1 --report <report.md> [--profile <name> --mode <name>] [--matched <matched.jsonl> --matched-exit 0|1 --paced <paced.jsonl> --paced-exit 0|1 --pace <samples>]"
                    );
                if (curves != null && paced && curves.Condition == "grid")
                    throw new JoinedInput.Stop(
                        2,
                        "run: --condition grid with --paced: pacing the grid is refused (adr-0003); name one condition"
                    );
                if (voices != null && paced)
                    throw new JoinedInput.Stop(
                        2,
                        "run: --voices with --paced: paced voices are refused (adr-0003)"
                    );
                return FastRun(
                    args[3],
                    args[5],
                    args[7],
                    args[9],
                    int.Parse(args[11]),
                    args[13],
                    named ? args[15] : null,
                    named ? args[17] : null,
                    grammarJson,
                    slots,
                    commands,
                    paced ? args[b + 1] : null,
                    paced ? int.Parse(args[b + 3]) : 0,
                    paced ? args[b + 5] : null,
                    paced ? int.Parse(args[b + 7]) : 0,
                    pace,
                    curves,
                    voices,
                    probe,
                    gated
                );
            }
            catch (JoinedInput.Stop stop)
            {
                foreach (string line in stop.Lines)
                    Console.Error.WriteLine("bench: " + line);
                return stop.Code;
            }
            catch (Exception e)
            {
                if (reading == null)
                {
                    Console.Error.WriteLine("bench: " + e.GetType().Name + ": " + e.Message);
                    return 2;
                }
                string at =
                    e is JsonException je && je.LineNumber.HasValue
                        ? ":" + (je.LineNumber.Value + 1)
                        : "";
                Console.Error.WriteLine(
                    "bench: " + reading + at + ": " + e.GetType().Name + ": " + e.Message
                );
                return 2;
            }
        }

        static int FastRun(
            string dumpPath,
            string manifestPath,
            string pinPath,
            string root,
            int harnessExit,
            string reportPath,
            string profile,
            string mode,
            string grammarJson,
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            string matchedPath,
            int matchedExit,
            string pacedPath,
            int pacedExit,
            long pace,
            BenchCurves.Inputs curves,
            BenchVoices.Inputs voices,
            bool probe,
            bool gated
        )
        {
            reading = reportPath;
            if (File.Exists(reportPath))
                File.Delete(reportPath);
            string casesPath = Path.Combine(Path.GetDirectoryName(reportPath), "cases.json");
            if (File.Exists(casesPath))
                File.Delete(casesPath);
            string probePath = Path.Combine(Path.GetDirectoryName(reportPath), "partial-probe.md");
            if (File.Exists(probePath))
                File.Delete(probePath);
            Prelude prelude = FastPrelude(
                dumpPath,
                matchedPath == null ? null : 0,
                manifestPath,
                pinPath,
                root
            );
            if (curves != null)
            {
                curves.Pace = matchedPath == null ? null : 0;
                curves.Verb = "run";
                BenchCurves.Read(curves);
            }
            if (voices != null)
                BenchVoices.Read(voices, curves);
            string[] stagedFrom = prelude.StagedFrom;
            JoinedInput.Dump dump = prelude.Dump;
            JoinedInput.Manifest manifest = prelude.Manifest;
            JoinedInput.Pin pin = prelude.Pin;
            JsonElement voice = prelude.Voice;
            long endCases = prelude.EndCases;
            long endPassed = prelude.EndPassed;
            Dictionary<string, JoinedInput.DumpCase> matchedByCase = null;
            Dictionary<string, JoinedInput.DumpCase> pacedByCase = null;
            if (matchedPath != null)
            {
                reading = matchedPath;
                JoinedInput.Dump matched = JoinedInput.ReadDump(matchedPath, 16384);
                if (matched.Schema != 2)
                    throw new JoinedInput.Stop(2, matchedPath + ": schema 1, no positions");
                reading = pacedPath;
                JoinedInput.Dump twenty = JoinedInput.ReadDump(pacedPath, pace);
                if (twenty.Schema != 2)
                    throw new JoinedInput.Stop(2, pacedPath + ": schema 1, no positions");
                reading = null;
                JoinedInput.Dump pairing = curves == null ? prelude.Dump : curves.Dump;
                matchedByCase = BenchPaced.CheckMatched(pairing, matched);
                pacedByCase = BenchPaced.Paired(pairing, twenty, "20 ms");
            }

            Joined.GrammarPinGuard(grammarJson, pin, stagedFrom);
            (float tickRate, KeyValuePair<string, string>[] config) = Joined.RecogniserConfig();

            var dumpByCase = new Dictionary<string, JoinedInput.DumpCase>(StringComparer.Ordinal);
            foreach (JoinedInput.DumpCase c in dump.Cases)
                dumpByCase.Add(c.Name, c);
            var outcomes = new List<JoinedScorer.Outcome>();
            foreach (JoinedInput.ManifestCase c in manifest.Cases)
            {
                JoinedScorer.Outcome s = Joined.ScoreRecogniser(
                    c,
                    dumpByCase[c.Name],
                    slots,
                    commands
                );
                Joined.AppliedGrammarGuard(c.Name, s.AppliedGrammar, pin);
                outcomes.Add(s);
            }

            long t = (long)JoinedRecogniser.TickRate;
            var rows = new List<BenchReport.Case>();
            var words = new List<(string[] Ref, JoinedInput.Word[] Hyp)>();
            var classes = new List<(string Class, int ExtraFires)>();
            var fast = new List<BenchCurves.Entry>();
            for (int i = 0; i < manifest.Cases.Count; i++)
            {
                JoinedInput.ManifestCase c = manifest.Cases[i];
                JoinedInput.DumpCase d = dumpByCase[c.Name];
                JoinedScorer.Outcome s = outcomes[i];
                BenchReport.Case row = Row(
                    c,
                    d,
                    s,
                    t,
                    out string[] reference,
                    out JoinedInput.Word[] hypothesis
                );
                rows.Add(row);
                words.Add((reference, hypothesis));
                classes.Add((s.Class, s.ExtraFires));
                fast.Add(
                    new BenchCurves.Entry
                    {
                        C = c,
                        D = d,
                        S = s,
                        Reference = reference,
                        Hypothesis = hypothesis,
                        Row = row,
                        Source = c.Name,
                        Condition = "clean",
                    }
                );
            }
            BenchMetrics.Scored scored = BenchMetrics.Score(words);
            BenchMetrics.CommandScore command = BenchMetrics.Command(classes);

            BenchReport.Conditioned conditioned = null;
            Dictionary<string, JoinedInput.DumpCase> condByCase = null;
            List<BenchCurves.Entry> entries = null;
            if (curves != null)
            {
                condByCase = new Dictionary<string, JoinedInput.DumpCase>(
                    StringComparer.Ordinal
                );
                foreach (JoinedInput.DumpCase c in curves.Dump.Cases)
                    condByCase.Add(c.Name, c);
                entries = new List<BenchCurves.Entry>();
                foreach (JoinedInput.ManifestCase c in curves.Manifest.Cases)
                {
                    JoinedInput.DumpCase d = condByCase[c.Name];
                    JoinedScorer.Outcome s = Joined.ScoreRecogniser(c, d, slots, commands);
                    Joined.AppliedGrammarGuard(c.Name, s.AppliedGrammar, pin);
                    BenchReport.Case row = Row(
                        c,
                        d,
                        s,
                        t,
                        out string[] reference,
                        out JoinedInput.Word[] hypothesis
                    );
                    (string Source, string Condition) clip = curves.Clips[c.Name];
                    entries.Add(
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
                conditioned = BenchCurves.Section(curves, fast, entries);
            }

            BenchReport.Paced section = null;
            Dictionary<string, BenchAb.Paced> timing = null;
            if (matchedPath != null)
                section = BenchPaced.Assemble(
                    curves == null ? manifest : curves.Manifest,
                    curves == null ? dumpByCase : condByCase,
                    matchedByCase,
                    pacedByCase,
                    curves == null ? outcomes : entries.ConvertAll(e => e.S),
                    pin,
                    slots,
                    commands,
                    t,
                    pace,
                    matchedExit,
                    pacedExit,
                    out timing
                );
            if (section != null && curves != null)
                section.Condition = curves.Condition;
            var header = new BenchReport.Header
            {
                Profile = profile,
                Mode = mode,
                Gain = dump.Gain,
                Libvosk = dump.Libvosk,
                ModelConf = dump.ModelConf,
                Grammar = dump.Grammar,
                StagedFrom = stagedFrom,
                TickRate = tickRate,
                Config = config,
                Voice = voice.GetString(),
                Provenance = manifest.Provenance,
                HarnessExit = harnessExit,
                EndCases = endCases,
                EndPassed = endPassed,
                Cases = dump.Cases.Count,
            };
            List<BenchVoices.Result> voiceResults =
                voices == null ? null : BenchVoices.Score(voices, pin, slots, commands, t);
            BenchReport.Voiced voiced =
                voices == null ? null : BenchVoices.Section(voices, voiceResults);
            string text = BenchReport.Build(
                header,
                rows,
                command,
                scored,
                section,
                conditioned,
                voiced
            );

            var clips = new List<BenchAb.Clip>();
            foreach (BenchCurves.Entry e in fast)
                clips.Add(Clip(e, null, curves == null ? timing : null, t));
            foreach (BenchCurves.Entry e in entries ?? new List<BenchCurves.Entry>())
                clips.Add(Clip(e, null, timing, t));
            foreach (BenchVoices.Result v in voiceResults ?? new List<BenchVoices.Result>())
            {
                var parts = new List<BenchVoices.Part> { v.Clean };
                foreach (BenchConditions.Step step in voices.Steps)
                    parts.Add(v.Crossed[step.Id]);
                foreach (BenchVoices.Part part in parts)
                {
                    foreach (BenchCurves.Entry e in part.Positives)
                        clips.Add(Clip(e, v.Id, null, t));
                    foreach (BenchCurves.Entry e in part.Negatives)
                        clips.Add(Clip(e, v.Id, null, t));
                }
            }
            var run = new BenchAb.RunHeader(
                stagedFrom,
                profile ?? "Automatic",
                mode ?? "Continuous",
                dump.Gain,
                dump.Libvosk,
                dump.ModelConf == null ? null : JoinedReport.ConfSha12(dump.ModelConf),
                dump.Grammar,
                tickRate,
                config,
                matchedPath != null,
                matchedPath == null ? null : pace,
                curves?.Condition,
                curves?.Seed.ToString(CultureInfo.InvariantCulture),
                voices?.Named.ToArray(),
                voices?.Status,
                curves != null || voices != null
            );

            // Built before any write, so a probe that stops leaves no report behind it.
            string probeText = probe
                ? BenchPartial.Build(
                    text,
                    fast,
                    entries,
                    voiceResults,
                    curves == null ? manifest : curves.Manifest,
                    pacedByCase,
                    pace,
                    slots,
                    commands,
                    gated
                )
                : null;

            reading = reportPath;
            BenchReport.Write(reportPath, text);
            reading = casesPath;
            BenchAb.WriteCases(casesPath, run, clips);
            if (probeText != null)
            {
                reading = probePath;
                BenchPartial.Write(probePath, probeText);
            }
            return 0;
        }

        static BenchAb.Clip Clip(
            BenchCurves.Entry e,
            string voice,
            Dictionary<string, BenchAb.Paced> timing,
            long t
        )
        {
            BenchAb.Paced paced = null;
            timing?.TryGetValue(e.C.Name, out paced);
            return new BenchAb.Clip(
                e.Condition,
                voice,
                e.C.Name,
                e.Source,
                e.C.Category,
                e.S.Class,
                BenchReport.Fire.Of(e.S.Fired),
                Audio(e.C, e.D, e.S, t),
                paced
            );
        }

        internal static Prelude FastPrelude(
            string dumpPath,
            long? pace,
            string manifestPath,
            string pinPath,
            string root
        )
        {
            reading = "./STAGED_FROM";
            string[] stagedFrom = JoinedInput.SplitLines(File.ReadAllText("STAGED_FROM"));
            reading = dumpPath;
            JoinedInput.Dump dump = JoinedInput.ReadDump(dumpPath, pace);
            if (dump.Schema != 2)
                throw new JoinedInput.Stop(2, dumpPath + ": schema 1, no positions");
            reading = manifestPath;
            JoinedInput.Manifest manifest = JoinedInput.ReadManifest(manifestPath);
            reading = pinPath;
            JoinedInput.Pin pin = JoinedInput.ReadPin(pinPath);
            reading = manifestPath;
            JsonElement manifestRoot = JoinedInput.ParseObject(
                File.ReadAllText(manifestPath, JoinedInput.StrictUtf8),
                manifestPath
            );
            if (
                !manifestRoot.TryGetProperty("voice", out JsonElement voice)
                || voice.ValueKind != JsonValueKind.String
            )
                throw new JoinedInput.Stop(2, manifestPath + ": no string `voice`");
            reading = dumpPath;
            string[] dumpLines = JoinedInput.SplitLines(
                File.ReadAllText(dumpPath, JoinedInput.StrictUtf8)
            );
            JsonElement end = JoinedInput.ParseObject(
                dumpLines[dumpLines.Length - 1],
                dumpPath + ":" + dumpLines.Length
            );
            long endCases = end.GetProperty("cases").GetInt64();
            long endPassed = end.GetProperty("passed").GetInt64();
            reading = root;
            TruthCheck(manifest, root);
            reading = null;
            JoinedInput.Join(dump, manifest, pin, pinned: true);

            var failing = new List<string>();
            int failedCases = 0;
            foreach (JoinedInput.DumpCase c in dump.Cases)
            {
                bool failed = false;
                if (c.Failures.Count > 0)
                {
                    failing.Add(
                        "self-check: case \""
                            + c.Name
                            + "\": failed decode: "
                            + string.Join("; ", c.Failures)
                    );
                    failed = true;
                }
                string[] expected = pin.Cases[c.Name];
                string[] actual = c.Finals.ToArray();
                if (Joined.FirstDifference(actual, expected) >= 0)
                {
                    failing.Add(
                        "self-check: case \""
                            + c.Name
                            + "\": finals expected "
                            + Joined.JsonArray(expected)
                            + ", actual "
                            + Joined.JsonArray(actual)
                    );
                    failed = true;
                }
                if (failed)
                    failedCases++;
            }
            if (failedCases > 0)
            {
                failing.Add(
                    "self-check failed on "
                        + failedCases
                        + "/"
                        + dump.Cases.Count
                        + " cases against the pin "
                        + pin.Path
                        + ": no numbers, no report"
                );
                throw new JoinedInput.Stop(3, failing.ToArray());
            }
            Console.Out.WriteLine(
                "self-check: "
                    + dump.Cases.Count
                    + "/"
                    + dump.Cases.Count
                    + " cases' finals equal the pin."
            );
            return new Prelude
            {
                StagedFrom = stagedFrom,
                Dump = dump,
                Manifest = manifest,
                Pin = pin,
                Voice = voice,
                EndCases = endCases,
                EndPassed = endPassed,
            };
        }

        static int MatchedCheck(
            string dumpPath,
            string manifestPath,
            string pinPath,
            string root,
            string matchedPath,
            long pace,
            BenchCurves.Inputs curves
        )
        {
            Prelude prelude = FastPrelude(dumpPath, 0, manifestPath, pinPath, root);
            JoinedInput.Dump fast = prelude.Dump;
            if (curves != null)
            {
                curves.Pace = 0;
                curves.Verb = "matched-check";
                BenchCurves.Read(curves);
                fast = curves.Dump;
            }
            reading = matchedPath;
            JoinedInput.Dump matched = JoinedInput.ReadDump(matchedPath, pace);
            if (matched.Schema != 2)
                throw new JoinedInput.Stop(2, matchedPath + ": schema 1, no positions");
            reading = null;
            BenchPaced.CheckMatched(fast, matched);
            int cases = fast.Cases.Count;
            Console.Out.WriteLine(
                curves == null
                    ? "matched-check: "
                        + cases
                        + "/"
                        + cases
                        + " cases' finals and first partials within 4096 samples of the fast dump's at pace "
                        + pace
                        + "."
                    : "matched-check: "
                        + cases
                        + "/"
                        + cases
                        + " conditioned clips' finals and first partials within 4096 samples of the conditioned fast dump's at pace "
                        + pace
                        + ", condition "
                        + curves.Condition
                        + "."
            );
            int measured = 0;
            int merged = 0;
            int mergedCases = 0;
            foreach (JoinedInput.DumpCase c in matched.Cases)
            {
                BenchPaced.Factor f = BenchPaced.Reads(c.Reads, c.Samples);
                measured += f.Measured;
                merged += f.Merged;
                if (f.Merged > 0)
                    mergedCases++;
            }
            Console.Out.WriteLine(
                "matched-check: read trace: "
                    + measured
                    + " measured reads, "
                    + merged
                    + " merged changes in "
                    + mergedCases
                    + "/"
                    + cases
                    + (curves == null ? " cases." : " conditioned clips.")
            );
            return 0;
        }

        internal static BenchReport.Case Row(
            JoinedInput.ManifestCase c,
            JoinedInput.DumpCase d,
            JoinedScorer.Outcome s,
            long t,
            out string[] reference,
            out JoinedInput.Word[] hypothesis
        )
        {
            BenchReport.Case row = Stamps(c, d, s, t);
            reference = BenchMetrics.Reference(c.Phrase, c.Segments);
            hypothesis = BenchMetrics.Hypothesis(d.Words);
            row.Wer =
                reference.Length == 0
                    ? "excluded (silence)"
                    : BenchMetrics.Align(reference, hypothesis).Wer.ToString();
            row.Pending =
                s.Pending && s.FireTimes.Length == 0 ? "pending, timed out"
                : s.Pending ? "pending"
                : "-";
            return row;
        }

        static BenchReport.Case Stamps(
            JoinedInput.ManifestCase c,
            JoinedInput.DumpCase d,
            JoinedScorer.Outcome s,
            long t
        )
        {
            var row = new BenchReport.Case
            {
                Name = c.Name,
                Category = c.Category,
                Class = s.Class,
                FinalCount = s.FinalCount,
                ExtraFires = s.ExtraFires,
                Fired = BenchReport.Fired(s.Class, BenchReport.Fire.Of(s.Fired)),
            };
            if (c.Speech.Length == 0)
            {
                row.FirstPartial = "n/a";
                row.Finals = "n/a";
                row.CommandEvent = "n/a";
                return row;
            }
            long e = c.Speech[^1].End;
            long r = d.SampleRate;
            var selected = Selected(d);
            var finals = new List<string>();
            foreach ((JoinedInput.DumpResult Result, string Text) f in selected.Finals)
                finals.Add(BenchReport.Offset(f.Result.Consumed.Value - e, r));
            row.FirstPartial =
                selected.FirstPartial == null
                    ? "none"
                    : BenchReport.Offset(selected.FirstPartial.Consumed.Value - e, r);
            row.Finals = finals.Count > 0 ? string.Join(", ", finals) : "none";
            long? k = FireFrame(s, t);
            row.CommandEvent = k.HasValue ? FrameOffset(k.Value, e, r, t) : "none";
            return row;
        }

        internal static (
            JoinedInput.DumpResult FirstPartial,
            List<(JoinedInput.DumpResult Result, string Text)> Finals
        ) Selected(JoinedInput.DumpCase d)
        {
            JoinedInput.DumpResult firstPartial = null;
            var finals = new List<(JoinedInput.DumpResult Result, string Text)>();
            foreach (JoinedInput.DumpResult x in d.Results)
            {
                using (JsonDocument doc = JsonDocument.Parse(x.Payload))
                {
                    JsonElement p = doc.RootElement;
                    if (!x.Final)
                    {
                        if (
                            firstPartial == null
                            && p.GetProperty("partial").GetString().Length > 0
                        )
                            firstPartial = x;
                    }
                    else
                    {
                        string text = p.GetProperty("text").GetString();
                        if (text.Length > 0)
                            finals.Add((x, text));
                    }
                }
            }
            return (firstPartial, finals);
        }

        internal static long? FireFrame(JoinedScorer.Outcome s, long t) =>
            s.FireTimes.Length > 0 ? (long)Math.Round(s.FireTimes[0] * t) : (long?)null;

        internal static double FrameSeconds(long k, long e, long r, long t) =>
            BenchReport.Seconds(k * r - t * e, t * r);

        internal static string FrameOffset(long k, long e, long r, long t) =>
            BenchReport.Shown(FrameSeconds(k, e, r, t));

        internal static BenchAb.Stages Audio(
            JoinedInput.ManifestCase c,
            JoinedInput.DumpCase d,
            JoinedScorer.Outcome s,
            long t
        )
        {
            if (c.Speech.Length == 0)
                return default;
            long e = c.Speech[^1].End;
            long r = d.SampleRate;
            var selected = Selected(d);
            long? k = FireFrame(s, t);
            return new BenchAb.Stages(
                selected.FirstPartial == null
                    ? null
                    : BenchReport.Seconds(selected.FirstPartial.Consumed.Value - e, r),
                selected.Finals.Count == 0
                    ? null
                    : BenchReport.Seconds(selected.Finals[^1].Result.Consumed.Value - e, r),
                k.HasValue ? FrameSeconds(k.Value, e, r, t) : null
            );
        }

        internal static void Expect(string where, string what, string actual, string expected)
        {
            checks++;
            bool ok = actual == expected;
            if (!ok)
                failures++;
            Console.WriteLine(
                $"{(ok ? "ok  " : "FAIL")}  {where, -28} {what, -52} got {actual}  want {expected}"
            );
        }

        static JoinedInput.Word[] Hyp(string spec)
        {
            var words = new List<JoinedInput.Word>();
            foreach (string item in spec.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int at = item.LastIndexOf('@');
                words.Add(
                    new JoinedInput.Word
                    {
                        Text = item.Substring(0, at),
                        Conf = float.Parse(item.Substring(at + 1), CultureInfo.InvariantCulture),
                    }
                );
            }
            return words.ToArray();
        }

        static List<(double Conf, bool Correct)> Pairs(string spec)
        {
            var pairs = new List<(double Conf, bool Correct)>();
            foreach (string item in spec.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                pairs.Add(
                    (
                        double.Parse(item.Substring(2), CultureInfo.InvariantCulture),
                        item[0] == 'R'
                    )
                );
            return pairs;
        }

        static string Aligned((string[] Ref, JoinedInput.Word[] Hyp) c)
        {
            var a = BenchMetrics.Align(c.Ref, c.Hyp);
            var correct = new char[a.Correct.Length];
            for (int k = 0; k < correct.Length; k++)
                correct[k] = a.Correct[k] ? 'T' : 'F';
            return $"S={a.S} D={a.D} I={a.I} N={a.N} correct={new string(correct)} wer={a.Wer}";
        }

        static string Totals(BenchMetrics.Scored s) =>
            $"S={s.S} D={s.D} I={s.I} N={s.N} stray={s.Stray} wer={s.Wer}";

        static JoinedInput.DumpCase Timeline(
            long? partial,
            params (string Text, long Consumed)[] finals
        )
        {
            var d = new JoinedInput.DumpCase { Name = "toy", SampleRate = 48000 };
            long seq = 0;
            if (partial.HasValue)
                d.Results.Add(
                    new JoinedInput.DumpResult
                    {
                        Seq = seq++,
                        Final = false,
                        Consumed = partial,
                        Payload = "{\"partial\":\"fire\"}",
                    }
                );
            foreach ((string Text, long Consumed) f in finals)
                d.Results.Add(
                    new JoinedInput.DumpResult
                    {
                        Seq = seq++,
                        Final = true,
                        Consumed = f.Consumed,
                        Payload = "{\"text\":\"" + f.Text + "\"}",
                    }
                );
            return d;
        }

        static string Factored(BenchPaced.Factor f) =>
            $"measured={f.Measured} merged={f.Merged} decode_us={f.Decode} samples={f.Samples} factor={BenchPaced.Ratio(f.Decode, f.Samples, 48000)}";

        static string Found(List<string> lines) =>
            lines.Count == 0 ? "none" : string.Join(" | ", lines);

        internal static string Caught(Func<string> f)
        {
            try
            {
                return f();
            }
            catch (JoinedInput.Stop stop)
            {
                return "stop " + stop.Code + ": " + stop.Lines[0];
            }
        }

        static string CaughtAll(Func<string> f)
        {
            try
            {
                return f();
            }
            catch (JoinedInput.Stop stop)
            {
                return "stop " + stop.Code + ": " + string.Join(" | ", stop.Lines);
            }
        }

        static string Rendered(BenchReport.Paced paced)
        {
            var h = new BenchReport.Header
            {
                Gain = -18,
                Libvosk = "v",
                Grammar = Array.Empty<string>(),
                StagedFrom = Array.Empty<string>(),
                Config = Array.Empty<KeyValuePair<string, string>>(),
                Voice = "toy",
                Provenance = "toy",
            };
            string text = BenchReport.Build(
                h,
                new List<BenchReport.Case>(),
                BenchMetrics.Command(Array.Empty<(string Class, int ExtraFires)>()),
                BenchMetrics.Score(Array.Empty<(string[] Ref, JoinedInput.Word[] Hyp)>()),
                paced
            );
            var picked = new List<string>();
            foreach (string line in text.Split('\n'))
                if (line.StartsWith("- Mode:") || line.StartsWith("- Paced harness exits:") || line.StartsWith("## Paced"))
                    picked.Add(line);
            return string.Join(" | ", picked);
        }

        static string ReadLines(string text, long? pace)
        {
            string path = Path.GetTempFileName();
            string Shown(long? v) =>
                v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "none";
            try
            {
                File.WriteAllText(path, text, JoinedInput.StrictUtf8);
                JoinedInput.Dump dump = JoinedInput.ReadDump(path, pace);
                JoinedInput.DumpCase c = dump.Cases[0];
                return "pace="
                    + Shown(dump.Pace)
                    + " wall="
                    + Shown(c.Results[0].Wall)
                    + " push="
                    + (
                        c.Pushes == null
                            ? "none"
                            : c.Pushes[0].End + "," + c.Pushes[0].Due + "," + c.Pushes[0].Made
                    )
                    + " read="
                    + (
                        c.Reads == null
                            ? "none"
                            : c.Reads[0].Consumed + "," + c.Reads[0].At + "," + c.Reads[0].Pushed
                    );
            }
            catch (JoinedInput.Stop stop)
            {
                string prefix = path + ":";
                string line = stop.Lines[0];
                return "stop "
                    + stop.Code
                    + ": "
                    + (
                        line.StartsWith(prefix, StringComparison.Ordinal)
                            ? line.Substring(prefix.Length)
                            : line
                    );
            }
            finally
            {
                File.Delete(path);
            }
        }

        static int MetricsCheck(VoxrSlotDefinition[] slots, VoxrCommandDefinition[] commands)
        {
            var c1 = (BenchMetrics.Reference("fire missiles", null), Hyp("fire@1 torpedoes@0.5"));
            var c2 = (BenchMetrics.Reference(null, new[] { "cease", "fire" }), Hyp("fire@1"));
            var c3 = (BenchMetrics.Reference("disengage", null), Hyp("disengage@1 now@0.5"));
            var c4 = (BenchMetrics.Reference("alpha one", null), Hyp("one@0.5 alpha@0.5"));
            var c5 = (
                BenchMetrics.Reference("resume fire", null),
                Hyp("[unk]@0.5 resume@1 fire@1")
            );
            var silence = (Array.Empty<string>(), Hyp("[unk]@0.5 fire@0.5"));

            Expect("1", "F7 align: a substitution", Aligned(c1), "S=1 D=0 I=0 N=2 correct=TF wer=0.5000");
            Expect("2", "F7 align: segments joined, a deletion", Aligned(c2), "S=0 D=1 I=0 N=2 correct=T wer=0.5000");
            Expect("3", "F7 align: an insertion", Aligned(c3), "S=0 D=0 I=1 N=1 correct=TF wer=1.0000");
            Expect("4", "F7 align: a three-way tie, diagonal first", Aligned(c4), "S=2 D=0 I=0 N=2 correct=FF wer=1.0000");
            Expect("5", "F7 align: [unk] kept, inserted", Aligned(c5), "S=0 D=0 I=1 N=2 correct=FTT wer=0.5000");

            var corpus = BenchMetrics.Score(new[] { c1, c2, c3, c4, c5, silence });
            Expect("6", "F7 score: rows 1-5 and silence", Totals(corpus), "S=3 D=1 I=2 N=9 stray=2 wer=0.6667");
            Expect("7", "F8 ECE: row 6", corpus.Ece.ToString(), "0.2500");
            Expect("8", "F8 NCE: row 6", corpus.Nce.ToString(), "0.5000");

            var w9 = Pairs("R@1 W@1 R@0.25 R@0.25 W@0");
            Expect("9", "F8 ECE: three bins", BenchMetrics.Ece(w9).ToString(), "0.5000");
            Expect("10", "F8 NCE: row 9", BenchMetrics.Nce(w9).ToString(), "undefined (a wrong word at confidence 1)");

            var w11 = Pairs("R@1 R@0.5 W@0.5 W@0");
            Expect("11", "F8 NCE: finite", BenchMetrics.Nce(w11).ToString(), "0.5000");
            Expect("12", "F8 ECE: row 11", BenchMetrics.Ece(w11).ToString(), "0.0000");

            Expect("13", "F8 NCE: all right", BenchMetrics.Nce(Pairs("R@0.5 R@0.75")).ToString(), "undefined (all words right)");
            Expect("14", "F8 NCE: all wrong", BenchMetrics.Nce(Pairs("W@0.5 W@0.25")).ToString(), "undefined (all words wrong)");
            Expect("15", "F8 NCE: a right word at 0", BenchMetrics.Nce(Pairs("R@0 W@0.5")).ToString(), "undefined (a right word at confidence 0)");
            Expect("16", "F8 ECE: no words", BenchMetrics.Ece(Pairs("")).ToString(), "undefined (no words)");
            Expect("17", "F8 NCE: no words", BenchMetrics.Nce(Pairs("")).ToString(), "undefined (no words)");

            var cmd = BenchMetrics.Command(
                new[]
                {
                    ("correct-fire", 0),
                    ("correct-fire", 1),
                    ("wrong-slots", 0),
                    ("wrong-intent", 3),
                    ("missed", 0),
                    ("correct-no-fire", 0),
                    ("false-fire", 1),
                }
            );
            var counts = new List<string>();
            for (int k = 0; k < JoinedScorer.Classes.Length; k++)
                counts.Add(JoinedScorer.Classes[k] + "=" + cmd.Counts[k]);
            Expect("18", "F6 counts", string.Join(" ", counts), "correct-fire=2 correct-no-fire=1 wrong-slots=1 wrong-intent=1 missed=1 false-fire=1");
            Expect("19", "F6 intent accuracy: row 18", cmd.Intent.ToString(), "0.6000");
            Expect("20", "F6 semantic accuracy: row 18", cmd.Semantic.ToString(), "0.4000");
            Expect("21", "F6 phantom rate: row 18", cmd.Phantom.ToString(), "0.8000");

            var none = BenchMetrics.Command(new[] { ("correct-no-fire", 0), ("false-fire", 2) });
            Expect(
                "22",
                "F6 rates: no expected intent",
                none.Intent + " | " + none.Semantic + " | " + none.Phantom,
                "undefined (no cases with an expected intent) | undefined (no cases with an expected intent) | undefined (no cases with an expected intent)"
            );

            var silent = BenchMetrics.Score(new[] { (Array.Empty<string>(), Hyp("fire@0.5")) });
            Expect("23", "F7 score: silence only", Totals(silent), "S=0 D=0 I=0 N=0 stray=1 wer=undefined (no reference words)");

            long t = (long)JoinedRecogniser.TickRate;
            var toy = new JoinedInput.ManifestCase
            {
                Name = "toy",
                Category = "toy",
                Speech = new[] { (0L, 48000L) },
            };
            var toyDump = new JoinedInput.DumpCase
            {
                SampleRate = 48000,
                Results =
                {
                    new JoinedInput.DumpResult { Final = false, Consumed = 24000, Payload = "{\"partial\":\"fire\"}" },
                    new JoinedInput.DumpResult { Final = true, Consumed = 48000, Payload = "{\"text\":\"fire\"}" },
                    new JoinedInput.DumpResult { Final = true, Consumed = 52800, Payload = "{\"text\":\"missiles\"}" },
                },
            };
            var toyOutcome = new JoinedScorer.Outcome { Class = "correct-fire", FireTimes = new[] { 1.5 } };
            BenchReport.Case stamped = Stamps(toy, toyDump, toyOutcome, t);
            Expect(
                "24",
                "F4 stamps: partial, finals, command event",
                stamped.FirstPartial + " | " + stamped.Finals + " | " + stamped.CommandEvent,
                "-0.500 | 0.000, +0.100 | +0.500"
            );

            var quiet = new JoinedInput.ManifestCase
            {
                Name = "toy-silence",
                Category = "toy",
                Speech = Array.Empty<(long Start, long End)>(),
            };
            BenchReport.Case unstamped = Stamps(quiet, toyDump, toyOutcome, t);
            Expect(
                "25",
                "F4 stamps: a silence case",
                unstamped.FirstPartial + " | " + unstamped.Finals + " | " + unstamped.CommandEvent,
                "n/a | n/a | n/a"
            );

            Expect("26", "F8 ECE: a float confidence on a decile edge", BenchMetrics.Ece(new[] { ((double)0.7f, true), (0.75, false) }).ToString(), "0.2250");

            var s27 = BenchPaced.Split(43200, 912000, 48000, 48000, 96000);
            Expect("27", "F2 split: a stamp before the end of speech", s27.Audio + " | " + s27.Wall + " | " + s27.Compute, "-0.100 | -0.088 | +0.012");
            var s28 = BenchPaced.Split(72000, 1534000, 48000, 48000, 96000);
            Expect("28", "F2 split: a stamp after the end of speech", s28.Audio + " | " + s28.Wall + " | " + s28.Compute, "+0.500 | +0.534 | +0.034");
            var s29 = BenchPaced.Split(150000, 3200000, 48000, 48000, 96000);
            Expect("29", "F3 split: a flush result", s29.Audio + " | " + s29.Wall + " | " + s29.Compute, "+2.125 | unpaced | unpaced");
            var s30 = BenchPaced.CommandSplit(135, 144, 48000, 48000, t);
            Expect("30", "F5 command split: fast, paced, paced - fast", s30.Audio + " | " + s30.Wall + " | " + s30.Compute, "+0.500 | +0.600 | +0.100");

            var f31 = BenchPaced.Reads(new List<(long, long, long)> { (4096, 10000, 16384), (8192, 18600, 16384), (12288, 27000, 16384), (16384, 35600, 16384) }, 16384);
            Expect("31", "F4 factor: back-to-back reads, the last unmeasured", Factored(f31), "measured=3 merged=0 decode_us=25600 samples=12288 factor=0.1000");
            var f32 = BenchPaced.Reads(new List<(long, long, long)> { (4096, 0, 8192), (8192, 12800, 8192) }, 8192);
            Expect("32", "F4 factor: one measured read", Factored(f32), "measured=1 merged=0 decode_us=12800 samples=4096 factor=0.1500");
            Expect("33", "F4 factor: corpus of rows 31-32, summed", BenchPaced.Corpus(new List<BenchPaced.Factor> { f31, f32 }, 48000).ToString(), "0.1125");
            var f34 = BenchPaced.Reads(new List<(long, long, long)> { (4096, 0, 16384), (12288, 5000, 16384), (16384, 9000, 16384) }, 16384);
            Expect("34", "F4 factor: a merged change, no measured reads", Factored(f34), "measured=0 merged=1 decode_us=0 samples=0 factor=undefined (no measured reads)");

            Expect("35", "F9 lateness: the largest push lateness", BenchPaced.Lateness(new List<(long, long, long)> { (960, 20000, 20150), (1920, 40000, 40020), (2880, 60000, 61200) }), "1.200 ms");

            var fastCase = Timeline(24576, ("fire", 49152));
            Expect("36", "F6 matched check: each stamp 4096 apart", BenchPaced.Matched(fastCase, Timeline(28672, ("fire", 53248))) ?? "pass", "pass");
            Expect("37", "F6 matched check: a final 4097 apart", BenchPaced.Matched(fastCase, Timeline(28672, ("fire", 53249))) ?? "pass", "matched-check: case \"toy\": final 1 \"fire\" at consumed fast 49152, matched 53249: more than 4096 apart");
            Expect("38", "F6 matched check: an extra final", BenchPaced.Matched(fastCase, Timeline(28672, ("fire", 53248), ("missiles", 57344))) ?? "pass", "matched-check: case \"toy\": finals fast [\"fire\"], matched [\"fire\",\"missiles\"]");
            Expect("39", "F6 matched check: a first partial on one side", BenchPaced.Matched(fastCase, Timeline(null, ("fire", 53248))) ?? "pass", "matched-check: case \"toy\": first partial at consumed fast 24576, matched none");

            string pacedDump =
                string.Join(
                    "\n",
                    "{\"kind\":\"header\",\"schema\":2,\"decoderRate\":100,\"manifest\":\"m\",\"fixtures\":\"f\",\"model\":\"o\",\"gain\":-18,\"libvosk\":\"v\",\"grammar\":[],\"ringCapacity\":65536,\"pace\":960}",
                    "{\"kind\":\"case\",\"case\":\"toy\",\"samples\":96000,\"sampleRate\":48000}",
                    "{\"kind\":\"result\",\"case\":\"toy\",\"seq\":0,\"final\":false,\"pushed\":96000,\"prevPushed\":95040,\"consumed\":72000,\"origin\":0,\"wall\":1534000,\"payload\":{\"partial\":\"fire\"}}",
                    "{\"kind\":\"case-end\",\"case\":\"toy\",\"results\":1,\"pushed\":96000,\"consumed\":96000,\"errors\":[],\"pushes\":[[960,20000,20150]],\"reads\":[[4096,10000,16384]]}",
                    "{\"kind\":\"end\",\"cases\":1,\"passed\":1}"
                ) + "\n";
            string fastDump = pacedDump
                .Replace(",\"pace\":960", "")
                .Replace(",\"wall\":1534000", "")
                .Replace(",\"pushes\":[[960,20000,20150]]", "")
                .Replace(",\"reads\":[[4096,10000,16384]]", "");
            string unread = "pace=none wall=none push=none read=none";
            Expect("40", "Stamps reader: a paced dump read paced", ReadLines(pacedDump, 960), "pace=960 wall=1534000 push=960,20000,20150 read=4096,10000,16384");
            Expect("41", "Stamps reader: a paced dump read as today", ReadLines(pacedDump, null), unread);
            Expect("42", "Stamps reader: a pace other than expected", ReadLines(pacedDump, 16384), "stop 2: 1: `pace` 960, expected 16384");
            Expect("43", "Stamps reader: a paced dump read as fast", ReadLines(pacedDump, 0), "stop 2: 1: `pace` 960, expected none (a fast dump)");
            Expect("44", "Stamps reader: a paced result without wall", ReadLines(pacedDump.Replace(",\"wall\":1534000", ""), 960), "stop 2: 3: missing or mistyped field `wall`");
            Expect("45", "Stamps reader: a paced case-end without reads", ReadLines(pacedDump.Replace(",\"reads\":[[4096,10000,16384]]", ""), 960), "stop 2: 4: missing or mistyped field `reads`");
            Expect("46", "Stamps reader: a push not a triple", ReadLines(pacedDump.Replace("[[960,20000,20150]]", "[[960,20000]]"), 960), "stop 2: 4: missing or mistyped field `pushes`");
            Expect("47", "Stamps reader: a fast dump read paced", ReadLines(fastDump, 960), "stop 2: 1: no `pace`, expected 960");
            Expect("48", "Stamps reader: a fast dump read as fast", ReadLines(fastDump, 0), unread);
            Expect("49", "Stamps reader: a wall in a fast dump", ReadLines(fastDump.Replace("\"origin\":0", "\"origin\":0,\"wall\":1534000"), 0), "stop 2: 3: `wall` without `pace` in the header");

            JoinedInput.DumpCase paced50 = Timeline(null, ("fire", 72000));
            paced50.Samples = 96000;
            paced50.Finals.Add("fire");
            paced50.Results[0].Wall = 1534000;
            JoinedInput.DumpCase w50 = BenchPaced.WallView(paced50);
            Expect("50", "F5 wall view: consumed and r from the wall clock", w50.SampleRate + " " + w50.Samples + " " + w50.Results[0].Consumed + " " + w50.Results[0].Final + " " + w50.Finals.Count, "1000000 2000000 1534000 True 1");
            Expect("51", "F7 finding: an extra 20 ms final", Found(BenchPaced.Finding("toy", Timeline(null, ("fire", 48000)), Timeline(null, ("fire", 48000), ("missiles", 52800)), "correct-fire", "correct-fire")), "case \"toy\": finals fast [\"fire\"], 20 ms [\"fire\",\"missiles\"]");
            Expect("52", "F7 finding: the classes differ", Found(BenchPaced.Finding("toy", Timeline(null, ("fire", 48000)), Timeline(null, ("fire", 48000)), "correct-fire", "missed")), "case \"toy\": class fast correct-fire, 20 ms missed");
            Expect("53", "F7 finding: finals and classes equal", Found(BenchPaced.Finding("toy", Timeline(null, ("fire", 48000)), Timeline(null, ("fire", 48000)), "correct-fire", "correct-fire")), "none");
            JoinedInput.DumpCase twenty54 = Timeline(null, ("fire", 48000));
            twenty54.Failures.Add("unparseable result (`raw`) at seq 1");
            twenty54.Failures.Add("`errors` [\"boom\"]");
            Expect("54", "F7 finding: a failed decode in the 20 ms dump", Found(BenchPaced.Finding("toy", Timeline(null, ("fire", 48000)), twenty54, "correct-fire", "correct-fire")), "case \"toy\": failed decode in the 20 ms dump: unparseable result (`raw`) at seq 1; `errors` [\"boom\"]");

            var f55 = BenchCurves.FalseFire(0, 4, 192000, 48000);
            Expect("55", "F7 false fires: none in four cases", f55.PerCase + " | " + f55.PerHour, "0 — set too easy | 0 — set too easy");
            var f56 = BenchCurves.FalseFire(3, 3, 172800000, 48000);
            Expect("56", "F7 false fires: per case and per hour", f56.PerCase + " | " + f56.PerHour, "1.0000 | 3.0000");
            var f57 = BenchCurves.FalseFire(0, 0, 0, 48000);
            Expect("57", "F7 false fires: no negative cases", f57.PerCase + " | " + f57.PerHour, "undefined (no negative cases) | undefined (no negative cases)");
            var o58 = new JoinedScorer.Outcome { Class = "false-fire", ExtraFires = 2, FireTimes = new[] { 1.0, 2.0, 3.0 } };
            Expect("58", "F7 fires of a negative: first and extra", BenchCurves.Fires(o58).ToString(CultureInfo.InvariantCulture), "3");
            Expect("59", "F8 cell: a value with its n", BenchCurves.Cell(BenchMetrics.Value.Of(0.5), 2, 3), "0.5000 (n=2 phrases, 3 cases)");
            var r60 = new List<string[]> { new[] { "a", "b" }, new[] { "a", "b" }, new[] { "c" } };
            Expect("60", "F8 n: distinct reference texts, cases", BenchCurves.Phrases(r60) + " phrases, " + r60.Count + " cases", "2 phrases, 3 cases");

            string a61 = "a__s1.0-snr10.wav";
            string b61 = "b__s1.0-snr10.wav";
            var fast61 = new JoinedInput.Dump { Path = "x", Cases = { new JoinedInput.DumpCase { Name = a61 }, new JoinedInput.DumpCase { Name = b61 } } };
            var other61 = new JoinedInput.Dump { Path = "x", Cases = { new JoinedInput.DumpCase { Name = b61 }, new JoinedInput.DumpCase { Name = a61 } } };
            Expect("61", "F13 pairing: conditioned clips, other order", Caught(() => BenchPaced.Paired(fast61, other61, "20 ms").Count.ToString(CultureInfo.InvariantCulture)), "2");
            var other62 = new JoinedInput.Dump { Path = "x", Cases = { new JoinedInput.DumpCase { Name = a61 }, new JoinedInput.DumpCase { Name = "c__s1.0-snr10.wav" } } };
            Expect("62", "F13 pairing: conditioned clips differ", Caught(() => BenchPaced.Paired(fast61, other62, "20 ms").Count.ToString(CultureInfo.InvariantCulture)), "stop 2: x: cases differ from the fast dump's: only in fast [\"b__s1.0-snr10.wav\"], only in 20 ms [\"c__s1.0-snr10.wav\"]");
            JoinedInput.DumpCase fast63 = Timeline(24576, ("fire", 49152));
            fast63.Name = a61;
            JoinedInput.DumpCase matched63 = Timeline(28672, ("fire", 53248));
            matched63.Name = a61;
            var fastDump63 = new JoinedInput.Dump { Path = "x", Cases = { fast63 } };
            Expect("63", "F13 matched check: a conditioned clip 4096 apart", Caught(() => BenchPaced.CheckMatched(fastDump63, new JoinedInput.Dump { Path = "x", Cases = { matched63 } }).Count.ToString(CultureInfo.InvariantCulture)), "1");
            JoinedInput.DumpCase matched64 = Timeline(28672, ("fire", 53249));
            matched64.Name = a61;
            Expect("64", "F13 matched check: a conditioned final 4097 apart", Caught(() => BenchPaced.CheckMatched(fastDump63, new JoinedInput.Dump { Path = "x", Cases = { matched64 } }).Count.ToString(CultureInfo.InvariantCulture)), "stop 3: matched-check: case \"a__s1.0-snr10.wav\": final 1 \"fire\" at consumed fast 49152, matched 53249: more than 4096 apart");

            string dir65 = "metrics-check-toy";
            Directory.CreateDirectory(dir65);
            try
            {
                File.WriteAllText(dir65 + "/stale.json", "{\"seed\":\"7\",\"grid\":[\"s1.0-snr10\"],\"gameAudio\":\"not supplied\"}", JoinedInput.StrictUtf8);
                var stale65 = new BenchCurves.Inputs { ConditionsPath = dir65 + "/stale.json", Verb = "run", Condition = "s1.0-snr20", Seed = 7 };
                Expect(
                    "65",
                    "F11 stale cond/: the grid differs",
                    Caught(() =>
                    {
                        BenchCurves.Read(stale65);
                        return "read";
                    }),
                    "stop 2: run: metrics-check-toy/stale.json: written for seed 7, condition s1.0-snr10; this run: seed 7, condition s1.0-snr20: a stale cond/"
                );

                string a66 = "a__s1.0-snr20.wav";
                string b66 = "b__s1.0-snr20.wav";
                File.WriteAllText(dir65 + "/conditions.json", "{\"seed\":\"7\",\"grid\":[\"s1.0-snr20\"],\"gameAudio\":\"not supplied\",\"clips\":[{\"file\":\"" + a66 + "\",\"source\":\"a.wav\",\"condition\":\"s1.0-snr20\"}]}", JoinedInput.StrictUtf8);
                File.WriteAllText(dir65 + "/manifest.json", "{\"provenance\":\"toy\",\"cases\":[{\"file\":\"cond/" + a66 + "\",\"expectedIntent\":\"\",\"expectedSlots\":[]},{\"file\":\"cond/" + b66 + "\",\"expectedIntent\":\"\",\"expectedSlots\":[]}]}", JoinedInput.StrictUtf8);
                string Framed66(string name) =>
                    "{\"kind\":\"case\",\"case\":\"" + name + "\",\"samples\":48000,\"sampleRate\":48000}\n{\"kind\":\"case-end\",\"case\":\"" + name + "\",\"results\":0,\"pushed\":48000,\"consumed\":48000,\"errors\":[]}\n";
                File.WriteAllText(
                    dir65 + "/dump.jsonl",
                    "{\"kind\":\"header\",\"schema\":2,\"decoderRate\":100,\"manifest\":\"m\",\"fixtures\":\"f\",\"model\":\"o\",\"gain\":-18,\"libvosk\":\"v\",\"grammar\":[],\"ringCapacity\":65536}\n" + Framed66(a66) + Framed66(b66) + "{\"kind\":\"end\",\"cases\":2,\"passed\":2}\n",
                    JoinedInput.StrictUtf8
                );
                var missing66 = new BenchCurves.Inputs
                {
                    DumpPath = dir65 + "/dump.jsonl",
                    ManifestPath = dir65 + "/manifest.json",
                    ConditionsPath = dir65 + "/conditions.json",
                    Verb = "matched-check",
                    Condition = "s1.0-snr20",
                    Seed = 7,
                    Pace = 0,
                };
                Expect(
                    "66",
                    "F11 a manifest case not in the sidecar's clips",
                    Caught(() =>
                    {
                        BenchCurves.Read(missing66);
                        return "read";
                    }),
                    "stop 2: matched-check: metrics-check-toy/manifest.json: case \"b__s1.0-snr20.wav\" is not in metrics-check-toy/conditions.json"
                );
            }
            finally
            {
                Directory.Delete(dir65, true);
            }

            BenchCurves.Entry Entry67(string name, string category, string intent, string cls, double[] fires, string phrase, string hyp, long samples, string source, string condition) =>
                new BenchCurves.Entry
                {
                    C = new JoinedInput.ManifestCase { Name = name, Category = category, ExpectedIntent = intent },
                    D = new JoinedInput.DumpCase { Name = name, Samples = samples, SampleRate = 48000 },
                    S = new JoinedScorer.Outcome { Class = cls, FireTimes = fires },
                    Reference = BenchMetrics.Reference(phrase, null),
                    Hypothesis = Hyp(hyp),
                    Source = source,
                    Condition = condition,
                };
            using (
                JsonDocument sidecar67 = JsonDocument.Parse(
                    "{\"seed\":\"7\",\"grid\":[\"s1.0-snr20\"],\"noise\":\"generated (pink Gaussian)\",\"room\":\"synthetic (exponential decay)\",\"gameAudio\":\"not supplied\",\"highPassHz\":100,\"peakHz\":3000,\"peakGainDb\":4,\"peakQ\":1,\"lowPassHz\":7000,\"drrDb\":10,\"levelRange\":[0.04,0.4],\"levelDistribution\":\"log-uniform\"}"
                )
            )
            {
                var x67 = new BenchCurves.Inputs
                {
                    Condition = "s1.0-snr20",
                    Steps = BenchConditions.Steps("s1.0-snr20", false),
                    Sidecar = sidecar67.RootElement,
                };
                var fast67 = new List<BenchCurves.Entry> { Entry67("p.wav", "toy", "fire", "correct-fire", new[] { 1.0 }, "fire", "fire@1", 48000, "p.wav", "clean") };
                var conditioned67 = new List<BenchCurves.Entry>
                {
                    Entry67("n.wav", BenchConditions.OutOfSet, "", "correct-no-fire", Array.Empty<double>(), "stand by", "", 96000, "n.wav", "clean"),
                    Entry67("p__s1.0-snr20.wav", "toy", "fire", "missed", Array.Empty<double>(), "fire", "", 48000, "p.wav", "s1.0-snr20"),
                    Entry67("n__s1.0-snr20.wav", BenchConditions.OutOfSet, "", "false-fire", new[] { 1.0, 2.0 }, "stand by", "", 96000, "n.wav", "s1.0-snr20"),
                };
                BenchReport.Conditioned section67 = BenchCurves.Section(x67, fast67, conditioned67);
                var curve67 = section67.Curves[0];
                var negative67 = section67.Negatives[0];
                Expect(
                    "67",
                    "F11 Section: intent and false-fire cells, one step",
                    string.Join(
                        " | ",
                        curve67.Title,
                        curve67.Rows[0][1],
                        curve67.Rows[0][2],
                        curve67.Rows[6][2],
                        negative67.Rows[0][2],
                        negative67.Rows[0][3],
                        negative67.Rows[1][3]
                    ),
                    "Speed 1.0 | 1.0000 (n=1 phrases, 1 cases) | 0.0000 (n=1 phrases, 1 cases) | 2.0000 (n=1 phrases, 1 cases) | 0 — set too easy (fires 0, cases 1, 2.0 s) | 2.0000 (fires 2, cases 1, 2.0 s) | 3600.0000 (fires 2, cases 1, 2.0 s)"
                );
            }

            var even = new BenchAb.Flips(52, 50, 50, 0, 0);
            var fires = new BenchAb.FalseFires(1, 1, 20, null);
            var p90 = new BenchAb.CommandP90(0.3, 0.3, 40);
            string Verdict(BenchAb.Flips f, BenchAb.FalseFires n, BenchAb.CommandP90 c) =>
                string.Join(
                    " | ",
                    BenchAb.Verdict(new List<BenchAb.Summary> { new BenchAb.Summary(new BenchAb.Block("clean", null), f, n, c) })
                );
            string P(int b, int c) => BenchAb.McNemar(b, c).ToString("R", CultureInfo.InvariantCulture);
            Expect("68", "A1 McNemar b=5, c=0: p, no stop", P(5, 0) + " | " + Verdict(new BenchAb.Flips(52, 52, 47, 5, 0), fires, p90), "0.0625 | verdict: no regression found");
            Expect("69", "A1 McNemar b=6, c=0: p, a stop", P(6, 0) + " | " + Verdict(new BenchAb.Flips(52, 52, 46, 6, 0), fires, p90), "0.03125 | verdict: STOP — (a) McNemar, B wrong where A is right (condition clean, TTS fixtures): b = 6, c = 0, n = 6 discordant of 52 cases, p = 0.03125");
            Expect("70", "A1 McNemar b+c=5: too few to test", new BenchAb.Flips(52, 50, 49, 3, 2).Text, "b = 3, c = 2, n = 5 discordant of 52 cases: too few discordant cases to test (n < 6)");
            var ranked = BenchAb.Percentiles(new[] { 0.3, -0.1, 0.5, 0.2, 0.9, 0.4, 0.1, 0.8, 0.6, 0.7 });
            var ranked5 = BenchAb.Percentiles(new[] { 15.0, 20, 35, 40, 50 });
            string Ranks((double? P50, double? P90, double? P99, int N) r) =>
                string.Join(" ", Array.ConvertAll(new[] { r.P50, r.P90, r.P99 }, v => v.Value.ToString("R", CultureInfo.InvariantCulture))) + " (n=" + r.N + ")";
            Expect("71", "A1 nearest-rank p50/p90/p99", Ranks(ranked) + " | " + Ranks(ranked5), "0.4 0.8 0.9 (n=10) | 35 50 50 (n=5)");
            Expect("72", "A1 guardrail (a) alone: STOP, its reason", Verdict(new BenchAb.Flips(52, 51, 44, 8, 1), fires, p90), "verdict: STOP — (a) McNemar, B wrong where A is right (condition clean, TTS fixtures): b = 8, c = 1, n = 9 discordant of 52 cases, p = 0.0390625");
            Expect("73", "A1 guardrail (b) alone: STOP, its reason", Verdict(even, new BenchAb.FalseFires(1, 2, 20, null), p90), "verdict: STOP — (b) false fires on the negative set, B more than A (condition clean, TTS fixtures): A fires 1, B fires 2 (n = 20 negative cases each)");
            Expect("74", "A1 guardrail (c) alone: STOP, its reason", Verdict(even, fires, new BenchAb.CommandP90(0.3, 0.311, 40)), "verdict: STOP — (c) p90 audio-time command event, B later than A (condition clean, TTS fixtures): A +0.300 s, B +0.311 s (n = 40 cases firing in both arms)");
            Expect("75", "A1 no guardrail: no regression found", Verdict(even, fires, p90), "verdict: no regression found");
            Expect("76", "A1 c > b significant: no gain claimed", Verdict(new BenchAb.Flips(52, 46, 52, 0, 6), fires, p90), "verdict: no regression found | note: in condition clean, TTS fixtures, c > b with p < 0.05 (b = 0, c = 6, n = 6 discordant of 52 cases, p = 0.03125); the flips are shown in that block below, and a TTS result never proves a gain (adr-0008)");

            VoxrCommand Command(string intent, params (string Name, string Value)[] slots) =>
                new VoxrCommand(intent, Array.ConvertAll(slots, s => new VoxrSlotMatch(s.Name, s.Value)), 0.9f, 0.9f, intent);
            var wrong77 = new JoinedScorer.Outcome
            {
                Class = "wrong-intent",
                FireTimes = new[] { 1.0 },
                Fired = new[] { Command("orient_to_heading", ("heading", "two seven zero")) },
            };
            var run77 = new BenchAb.RunHeader(new[] { "toy" }, "ModelDefault", "fast", -18, "v", "c", Array.Empty<string>(), 100, Array.Empty<KeyValuePair<string, string>>(), false, null, "clean", "", null, null, false);
            var clip77 = new BenchAb.Clip("clean", null, "a.wav", "a.wav", "toy", wrong77.Class, BenchReport.Fire.Of(wrong77.Fired), new BenchAb.Stages(null, null, null), null);
            string cases77 = "metrics-check-cases.json";
            try
            {
                BenchAb.WriteCases(cases77, run77, new List<BenchAb.Clip> { clip77 });
                BenchAb.Clip read77 = BenchAb.ReadCases(cases77).Clips[0];
                Expect("77", "issue-209 cases.json: a wrong intent's fired", read77.Fires + " | " + BenchReport.Fired(read77.Class, read77.Fired), "1 | orient_to_heading(heading=two seven zero)");
                File.WriteAllText(cases77, File.ReadAllText(cases77).Replace("\"fires\": 1", "\"fires\": 2"), JoinedInput.StrictUtf8);
                Expect(
                    "78",
                    "issue-209 cases.json: fires disagrees with fired",
                    Caught(() => BenchAb.ReadCases(cases77).Clips.Count.ToString(CultureInfo.InvariantCulture)),
                    "stop 2: ab: metrics-check-cases.json: FormatException: case \"a.wav\": `fires` 2 disagrees with `fired`'s 1: no comparison"
                );
            }
            finally
            {
                File.Delete(cases77);
            }
            var false79 = new JoinedScorer.Outcome
            {
                Class = "false-fire",
                FireTimes = new[] { 1.0, 1.5 },
                Fired = new[] { Command("a", ("x", "1")), Command("b") },
            };
            Expect("79", "issue-209 Fired cell: a false fire, two fires", Stamps(toy, toyDump, false79, t).Fired, "a(x=1); b()");
            var correct80 = new JoinedScorer.Outcome
            {
                Class = "correct-fire",
                FireTimes = new[] { 1.5 },
                Fired = new[] { Command("fire") },
            };
            Expect("80", "issue-209 Fired cell: a correct fire", Stamps(toy, toyDump, correct80, t).Fired, "-");

            JoinedInput.DumpCase Named(JoinedInput.DumpCase d, string name)
            {
                d.Name = name;
                return d;
            }
            var fast81 = new JoinedInput.Dump { Path = "x", Cases = { Named(Timeline(24576, ("fire", 49152)), "a"), Named(Timeline(24576, ("fire", 49152)), "b"), Named(Timeline(24576, ("fire", 49152)), "c") } };
            JoinedInput.DumpCase failed81 = Named(Timeline(28672, ("fire", 53248)), "c");
            failed81.Failures.Add("`errors` [\"boom\"]");
            var matched81 = new JoinedInput.Dump { Path = "x", Cases = { Named(Timeline(28672, ("fire", 53248)), "a"), Named(Timeline(28672, ("fire", 53249)), "b"), failed81 } };
            Expect("81", "GAP-1 matched check: two of three cases fail", CaughtAll(() => BenchPaced.CheckMatched(fast81, matched81).Count.ToString(CultureInfo.InvariantCulture)), "stop 3: matched-check: case \"b\": final 1 \"fire\" at consumed fast 49152, matched 53249: more than 4096 apart | matched-check: case \"c\": failed decode in the matched dump: `errors` [\"boom\"] | matched-check failed on 2/3 cases against the fast dump x: no numbers, no report");
            var twice82 = new JoinedInput.Dump { Path = "y", Cases = { Named(Timeline(null), "a"), Named(Timeline(null), "a") } };
            Expect("82", "GAP-1 pairing: a case twice", Caught(() => BenchPaced.Paired(new JoinedInput.Dump { Path = "x", Cases = { Named(Timeline(null), "a") } }, twice82, "20 ms").Count.ToString(CultureInfo.InvariantCulture)), "stop 2: y: case \"a\" twice");

            var paced83 = new BenchReport.Paced { Pace = 960, MatchedExit = 0, PacedExit = 1, Corpus = "0.1000" };
            Expect("83", "GAP-1 render: paced, clean", Rendered(paced83), "- Mode: paced — the harness's --dump run, 16384-sample pushes, then its --paced 16384 and --paced 960 passes at real speed | - Paced harness exits: matched (pace 16384) 0, 20 ms (pace 960) 1 | ## Paced");
            paced83.Condition = "s1.0-snr10";
            Expect("84", "BCN-4 render: paced under a condition", Rendered(paced83), "- Mode: paced — the harness's --dump run, 16384-sample pushes, then its --paced 16384 and --paced 960 passes at real speed over condition s1.0-snr10's conditioned clips | - Paced harness exits: matched (pace 16384) 0, 20 ms (pace 960) 1, both over condition s1.0-snr10 | ## Paced — condition s1.0-snr10");

            var case85 = new JoinedInput.ManifestCase
            {
                File = "n.wav",
                Name = "n.wav",
                Category = "out-of-set",
                ExpectedIntent = "",
                ExpectedSlots = Array.Empty<KeyValuePair<string, string>>(),
                Speech = Array.Empty<(long Start, long End)>(),
            };
            var manifest85 = new JoinedInput.Manifest { Path = "m", Provenance = "toy" };
            manifest85.Cases.Add(case85);
            JoinedInput.DumpCase Stamped85(string name)
            {
                JoinedInput.DumpCase d = Named(Timeline(null), name);
                d.SampleRate = 48000;
                d.Samples = 96000;
                d.Pushes = new List<(long End, long Due, long Made)> { (960, 20000, 20150) };
                d.Reads = new List<(long Consumed, long At, long Pushed)> { (4096, 10000, 16384), (8192, 18600, 16384), (12288, 27000, 16384), (16384, 35600, 16384) };
                return d;
            }
            var byCase85 = new Dictionary<string, JoinedInput.DumpCase> { ["n.wav"] = Named(Timeline(null), "n.wav") };
            var matched85 = new Dictionary<string, JoinedInput.DumpCase> { ["n.wav"] = Stamped85("n.wav") };
            var paced85 = new Dictionary<string, JoinedInput.DumpCase> { ["n.wav"] = Stamped85("n.wav") };
            JoinedScorer.Outcome probe85 = Joined.ScoreRecogniser(case85, BenchPaced.WallView(paced85["n.wav"]), slots, commands);
            var pin85 = new JoinedInput.Pin { Grammar = JsonSerializer.Deserialize<string[]>(probe85.AppliedGrammar) };
            BenchReport.Paced Assembled85(JoinedInput.Pin pin) =>
                BenchPaced.Assemble(manifest85, byCase85, matched85, paced85, new List<JoinedScorer.Outcome> { probe85 }, pin, slots, commands, t, 960, 0, 0, out _);
            string Section85(BenchReport.Paced p) =>
                string.Join("; ", p.Split.ConvertAll(r => r.Stage + " " + r.Audio + "/" + r.Wall + "/" + r.Compute))
                + " | "
                + string.Join("; ", p.Factors.ConvertAll(r => r.Case + " " + r.Factor + " measured=" + r.Measured + " merged=" + r.Merged + " late " + r.LateMatched + ", " + r.LatePaced))
                + " | corpus " + p.Corpus
                + " | findings " + Found(p.Finding);
            Expect("85", "GAP-1 assemble: a speechless case", Caught(() => Section85(Assembled85(pin85))), "first partial n/a/n/a/n/a; finals n/a/n/a/n/a; command event n/a/n/a/n/a | n.wav 0.1000 measured=3 merged=0 late 0.150 ms, 0.150 ms | corpus 0.1000 | findings none");
            var other86 = new JoinedInput.Pin { Path = "p", Grammar = new[] { "not", "the", "applied", "grammar" } };
            string guard86 = Caught(() => Section85(Assembled85(other86)));
            Expect("86", "GAP-1 assemble: the applied-grammar guard", guard86.Substring(0, Math.Max(0, guard86.IndexOf(": applied "))), "stop 2: applied-grammar guard: case \"n.wav\": the applied grammar differs from the pin's (p) at index 0");
            Expect("87", "BFR-2 guard: an applied grammar not JSON", Caught(() => { Joined.AppliedGrammarGuard("n.wav", "[\"a\", \"[unk]\"],\"b\"]", pin85); return "pass"; }), "stop 2: applied-grammar guard: case \"n.wav\": the applied grammar JSON is not an array of strings");

            Console.WriteLine();
            Console.WriteLine(
                $"{checks - failures}/{checks} metric checks verified against hand-computed toy cases."
            );
            return failures == 0 ? 0 : 1;
        }

        internal static int TruthCheck(JoinedInput.Manifest manifest, string root)
        {
            var missing = new List<string>();
            foreach (JoinedInput.ManifestCase c in manifest.Cases)
                if (c.Speech == null)
                    missing.Add(manifest.Path + ": case \"" + c.File + "\": no key `speech`");
            if (missing.Count > 0)
                throw new JoinedInput.Stop(2, missing.ToArray());

            var failed = new List<string>();
            foreach (JoinedInput.ManifestCase c in manifest.Cases)
            {
                short[] pcm = ReadPcm(Path.Combine(root, c.File));
                bool ok = TruthRule(pcm, c, c.Speech, TailSamples, out string detail);
                if (!ok)
                    failed.Add(c.Name);
                Console.WriteLine($"{(ok ? "ok  " : "FAIL")}  {c.Name, -68} {detail}");
            }

            int total = manifest.Cases.Count;
            if (failed.Count > 0)
                throw new JoinedInput.Stop(
                    2,
                    "truth check failed on "
                        + failed.Count
                        + "/"
                        + total
                        + " clips: "
                        + string.Join(", ", failed)
                );
            Console.WriteLine();
            Console.WriteLine(
                $"{total}/{total} clips' speech truth verified against the committed WAVs."
            );
            return 0;
        }

        internal static bool TruthRule(
            short[] pcm,
            JoinedInput.ManifestCase c,
            (long Start, long End)[] speech,
            long tail,
            out string detail
        )
        {
            string Shown(long? v) =>
                v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "none";

            int n =
                c.Segments != null && c.Segments.Length > 0 ? c.Segments.Length
                : !string.IsNullOrEmpty(c.Phrase) ? 1
                : 0;
            int k = speech.Length;
            bool ok;
            if (n > 0)
            {
                long? last = null;
                for (long i = (long)pcm.Length - tail - 1; i >= 0; i--)
                    if (Math.Abs((int)pcm[i]) >= TruthFloor)
                    {
                        last = i + 1;
                        break;
                    }
                long? end = k > 0 ? speech[k - 1].End : null;
                long? diff = end.HasValue && last.HasValue ? end - last : null;
                bool inClip = true;
                foreach (var span in speech)
                    if (span.End > pcm.Length)
                        inClip = false;
                ok =
                    k == n
                    && inClip
                    && diff.HasValue
                    && Math.Abs(diff.Value) <= FrameTolerance;
                detail =
                    $"segments={k}/{n} end={Shown(end)} last={Shown(last)} diff={Shown(diff)}";
            }
            else
            {
                long floorSamples = 0;
                foreach (short s in pcm)
                    if (Math.Abs((int)s) >= TruthFloor)
                        floorSamples++;
                ok = k == 0 && floorSamples == 0;
                detail = $"segments={k}/0 floor-samples={Shown(floorSamples)}";
            }
            return ok;
        }

        internal static short[] ReadPcm(string path)
        {
            float[] f;
            try
            {
                f = VoXR.Testing.VoxrWavReader.Read(File.ReadAllBytes(path), path);
            }
            catch (InvalidDataException x)
            {
                throw new JoinedInput.Stop(2, x.Message);
            }
            var pcm = new short[f.Length];
            for (int i = 0; i < pcm.Length; i++)
                pcm[i] = (short)(f[i] * 32768f);
            return pcm;
        }
    }
}
