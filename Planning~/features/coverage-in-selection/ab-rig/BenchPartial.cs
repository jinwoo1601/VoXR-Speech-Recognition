// ============================================================================
// Purpose:  The partial probe (r17-partial-probe): each clip re-run in one more staged world that puts every non-empty partial, as delivered, to the real parser's TryEagerCommit over the recogniser's buffer then the partial; the would-be fire per stability setting; each classed against the same world's first fire, and, ungated, scored against the clip's truth by JoinedScorer's class rule (r17-rescore); partial-probe.md per group, never pooled; and partial-check, its known-value toys
// Layer:    Planning.AbRig
// Owns:     BenchPartial (internal static class), BenchPartial.Cmd, BenchPartial.Fire, BenchPartial.Judged, BenchPartial.Probe, BenchPartial.Scored, BenchPartial.Setting (internal sealed records), BenchPartial.Class, BenchPartial.Truth (internal enums)
// Depends:  Bench, BenchAb, BenchCurves, BenchMetrics, BenchReport, BenchVoices, JoinedInput, JoinedRecogniser, JoinedScorer, UtteranceBuffer, VoxrCommandParser, VoxrCommandRecogniser, VoxrCommand, VoxrSlotMatch, VoxrSlotDefinition, VoxrCommandDefinition
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using VoXR;
using VoXR.Commands;

namespace AbRig
{
    static class BenchPartial
    {
        // Slots in a canonical order, so two commands compare equal exactly when JoinedScorer
        // would match every slot of one against the other: by name and value, wherever they sit.
        internal sealed record Cmd(string Intent, string Slots)
        {
            internal static Cmd Of(VoxrCommand c) =>
                Of(c.Intent, Array.ConvertAll(c.Slots ?? Array.Empty<VoxrSlotMatch>(), s => s.Name + "=" + s.Value));

            internal static Cmd Of(JoinedInput.ManifestCase truth) =>
                Of(truth.ExpectedIntent, Array.ConvertAll(truth.ExpectedSlots, s => s.Key + "=" + s.Value));

            static Cmd Of(string intent, string[] slots)
            {
                Array.Sort(slots, StringComparer.Ordinal);
                return new Cmd(intent, string.Join(", ", slots));
            }

            public override string ToString() => Intent + "(" + Slots + ")";
        }

        // Cmd is the equality key; Command is the whole command, which the truth is judged on.
        internal sealed record Fire(Cmd Cmd, double Time, VoxrCommand Command);

        // Commit and Command are set exactly when Verdict is Commit.
        internal sealed record Judged(
            long Consumed,
            double Time,
            string Text,
            EagerCommitVerdict Verdict,
            Cmd Commit,
            VoxrCommand Command
        );

        internal sealed record Probe(
            string Group,
            string Name,
            string Phrase,
            JoinedInput.ManifestCase Case,
            long Rate,
            List<Judged> Partials,
            Fire First
        )
        {
            internal bool Negative => string.IsNullOrEmpty(Case.ExpectedIntent);

            // The same partials judged with their word confidences (--partial-words); null ungated.
            internal List<Judged> GatedPartials { get; init; }

            internal float MinConfidence { get; init; }

            internal Probe Gated() => this with { Partials = GatedPartials };
        }

        internal enum Class
        {
            NoFire,
            Agree,
            Contradiction,
        }

        internal enum Truth
        {
            NoFire,
            Right,
            Wrong,
            NegativeFire,
        }

        internal sealed record Scored(Truth Truth, bool FinalRight)
        {
            internal bool Rescue => Truth == Truth.Right && !FinalRight;
        }

        internal sealed record Setting(string Label, Func<Probe, Fire> WouldFire);

        internal static readonly Setting[] Settings =
        {
            new Setting("k=1", p => Consecutive(p, 1)),
            new Setting("k=2", p => Consecutive(p, 2)),
            new Setting("k=3", p => Consecutive(p, 3)),
            new Setting("T=100 ms", p => Held(p, 100)),
            new Setting("T=200 ms", p => Held(p, 200)),
        };

        static Fire Consecutive(Probe p, int k)
        {
            Cmd current = null;
            int run = 0;
            foreach (Judged j in p.Partials)
            {
                run = j.Commit == null ? 0 : j.Commit == current ? run + 1 : 1;
                current = j.Commit;
                if (run == k)
                    return new Fire(current, j.Time, j.Command);
            }
            return null;
        }

        // In samples, so a partial exactly T after the Commit falls inside (t, t+T] whatever
        // the sample rate's binary expansion.
        static Fire Held(Probe p, int ms)
        {
            for (int i = 0; i < p.Partials.Count; i++)
            {
                Judged t = p.Partials[i];
                if (t.Commit == null)
                    continue;
                bool held = true;
                for (
                    int j = i + 1;
                    held
                        && j < p.Partials.Count
                        && (p.Partials[j].Consumed - t.Consumed) * 1000 <= ms * p.Rate;
                    j++
                )
                    held = p.Partials[j].Commit == t.Commit;
                if (held)
                    return new Fire(t.Commit, t.Time + ms / 1000.0, t.Command);
            }
            return null;
        }

        internal static Class Classify(Probe p, Fire wouldBe) =>
            wouldBe == null ? Class.NoFire
            : p.Negative || p.First == null || p.First.Cmd != wouldBe.Cmd ? Class.Contradiction
            : Class.Agree;

        internal static Scored Score(Probe p, Fire wouldBe) =>
            new Scored(
                wouldBe == null ? Truth.NoFire
                : p.Negative ? Truth.NegativeFire
                : Correct(p, wouldBe) ? Truth.Right
                : Truth.Wrong,
                p.First != null && Correct(p, p.First)
            );

        // The bench's own class rule, so right here means what report.md's correct-fire means.
        static bool Correct(Probe p, Fire f) =>
            JoinedScorer.Classify(true, f.Command, p.Case, out _) == "correct-fire";

        static double? TruthGain(Probe p, Fire wouldBe) =>
            Score(p, wouldBe).Truth == Truth.Right && p.First != null && p.First.Cmd == wouldBe.Cmd
                ? p.First.Time - wouldBe.Time
                : null;

        // One `## Truth` row: the wrong-fire rate, the wrong fires the final got right, the
        // rescues, the truth gain and the negative clips' would-be fires, never netted.
        internal static string[] TruthRow(Setting s, List<Probe> probes)
        {
            var fired = new List<Probe>();
            var gains = new List<double>();
            int wrong = 0;
            int finalRight = 0;
            int right = 0;
            int rescues = 0;
            int negatives = 0;
            int negativeFires = 0;
            foreach (Probe p in probes)
            {
                Fire w = s.WouldFire(p);
                Scored k = Score(p, w);
                if (p.Negative)
                    negatives++;
                switch (k.Truth)
                {
                    case Truth.NegativeFire:
                        negativeFires++;
                        break;
                    case Truth.Wrong:
                        fired.Add(p);
                        wrong++;
                        if (k.FinalRight)
                            finalRight++;
                        break;
                    case Truth.Right:
                        fired.Add(p);
                        right++;
                        if (k.Rescue)
                            rescues++;
                        if (TruthGain(p, w) is double gain)
                            gains.Add(gain);
                        break;
                }
            }
            var g = BenchAb.Percentiles(gains);
            return new[]
            {
                s.Label,
                Rate(wrong, fired.Count),
                Int(Phrases(fired)),
                Int(finalRight) + " of " + Int(wrong) + " wrong would-be fires",
                Int(rescues) + " of " + Int(right) + " right would-be fires",
                Gain(g.P50),
                Gain(g.P90),
                Int(g.N),
                Int(negativeFires) + "/" + Int(negatives),
            };
        }

        static FieldInfo Field(string name) =>
            typeof(VoxrCommandRecogniser).GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic
            )
            ?? throw new JoinedInput.Stop(
                2,
                "the staged VoxrCommandRecogniser has no field \"" + name + "\""
            );

        // payload is the partial's dump payload when gated, else null.
        static (Judged Ungated, Judged Gated) Judge(
            string name,
            VoxrCommandRecogniser command,
            string partial,
            string payload,
            long consumed,
            long rate
        )
        {
            var buffer = (UtteranceBuffer)Field("_buffer").GetValue(command);
            var parser = (VoxrCommandParser)Field("_parser").GetValue(command);
            if (parser == null)
                throw new JoinedInput.Stop(
                    2,
                    "partial-probe: case \"" + name + "\": no parser at a partial's delivery"
                );
            string head = buffer.PeekText();
            string[] tokens = (head + " " + partial).Split(
                VoxrCommandParser.SplitSeparator,
                StringSplitOptions.RemoveEmptyEntries
            );
            Judged ungated = Verdict(name, command, parser, tokens, null, consumed, rate);
            if (payload == null)
                return (ungated, null);
            int buffered = head.Split(VoxrCommandParser.SplitSeparator, StringSplitOptions.RemoveEmptyEntries).Length;
            if (buffered != buffer.ConfidenceCount)
                throw new JoinedInput.Stop(
                    2,
                    "partial-probe: case \""
                        + name
                        + "\": the buffer holds "
                        + Int(buffered)
                        + " tokens but "
                        + Int(buffer.ConfidenceCount)
                        + " confidences"
                );
            float[] confidence = Confidences(buffer.ConfidenceBuffer, buffered, tokens, PartialWords(name, payload));
            return (ungated, Verdict(name, command, parser, tokens, confidence, consumed, rate));
        }

        // The judged text's confidences: the buffer's own, token for token, then each partial
        // token's word conf as the parser aligns words to tokens; -1 where no word aligns.
        internal static float[] Confidences(float[] buffer, int buffered, string[] tokens, VoxrWord[] words)
        {
            var confidence = new float[tokens.Length];
            Array.Copy(buffer, confidence, buffered);
            VoxrCommandParser.FillAlignedConfidence(tokens[buffered..], words, confidence, buffered);
            return confidence;
        }

        // `partial_result` of a dump payload; none when the key is absent.
        internal static VoxrWord[] PartialWords(string name, string payload)
        {
            using JsonDocument doc = JsonDocument.Parse(payload);
            if (!doc.RootElement.TryGetProperty("partial_result", out JsonElement result))
                return Array.Empty<VoxrWord>();
            if (result.ValueKind != JsonValueKind.Array)
                throw new JoinedInput.Stop(2, "partial-probe: case \"" + name + "\": `partial_result` is not an array");
            var words = new List<VoxrWord>();
            foreach (JsonElement w in result.EnumerateArray())
            {
                if (
                    !w.TryGetProperty("word", out JsonElement word)
                    || word.ValueKind != JsonValueKind.String
                    || !w.TryGetProperty("conf", out JsonElement conf)
                    || conf.ValueKind != JsonValueKind.Number
                )
                    throw new JoinedInput.Stop(
                        2,
                        "partial-probe: case \"" + name + "\": a `partial_result` word lacks `word` or `conf`"
                    );
                words.Add(new VoxrWord(word.GetString(), conf.GetSingle(), 0f, 0f));
            }
            return words.ToArray();
        }

        static Judged Verdict(
            string name,
            VoxrCommandRecogniser command,
            VoxrCommandParser parser,
            string[] tokens,
            float[] confidence,
            long consumed,
            long rate
        )
        {
            string text = string.Join(" ", tokens);
            EagerCommitVerdict verdict = parser.TryEagerCommit(
                tokens,
                confidence,
                command.MinScore,
                JoinedRecogniser.ReadFloat(command, "minConfidence")
            );
            Cmd commit = null;
            VoxrCommand whole = default;
            if (verdict == EagerCommitVerdict.Commit)
            {
                foreach (VoxrCommandResult r in parser.Parse(text))
                    if (r.IsMatch)
                    {
                        commit = Cmd.Of(r.Command);
                        whole = r.Command;
                        break;
                    }
                if (commit == null)
                    throw new JoinedInput.Stop(
                        2,
                        "partial-probe: case \""
                            + name
                            + "\": TryEagerCommit commits \""
                            + text
                            + "\", which Parse matches to nothing"
                    );
            }
            return new Judged(consumed, (double)consumed / rate, text, verdict, commit, whole);
        }

        // One more world for the clip, the scored world's twin plus the partial observer. Where
        // the clip has a scored outcome its fires must equal this world's, intent, slots and
        // frame time: the proof that judging a partial mid-world perturbed nothing.
        internal static Probe Observe(
            string group,
            BenchCurves.Entry e,
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            Action<VoxrCommandRecogniser> setup = null,
            bool gated = false
        )
        {
            JoinedInput.DumpCase d = e.D;
            var partials = new List<Judged>();
            var gatedPartials = gated ? new List<Judged>() : null;
            float minConfidence = float.NaN;
            List<JoinedRecogniser.Observation> fires = JoinedRecogniser
                .RunWorld(
                    e.C.Name,
                    JoinedRecogniser.Timeline(e.C, d),
                    slots,
                    commands,
                    setup,
                    (command, o) =>
                    {
                        if (string.IsNullOrWhiteSpace(o.Text))
                            return;
                        minConfidence = JoinedRecogniser.ReadFloat(command, "minConfidence");
                        JoinedInput.DumpResult r = d.Results[o.Seq];
                        var (ungated, withWords) = Judge(
                            e.C.Name,
                            command,
                            o.Text,
                            gated ? r.Payload : null,
                            r.Consumed.Value,
                            d.SampleRate
                        );
                        partials.Add(ungated);
                        gatedPartials?.Add(withWords);
                    }
                )
                .FindAll(x => x.Kind == "event" && x.Event == "fire");
            if (e.S != null)
            {
                bool same = fires.Count == e.S.Fired.Length;
                for (int i = 0; same && i < fires.Count; i++)
                    same =
                        Cmd.Of(fires[i].Command) == Cmd.Of(e.S.Fired[i])
                        && fires[i].FrameTime == e.S.FireTimes[i];
                if (!same)
                {
                    var probed = fires.ConvertAll(f => Cmd.Of(f.Command) + " at " + Seconds(f.FrameTime));
                    var scored = new List<string>();
                    for (int i = 0; i < e.S.Fired.Length; i++)
                        scored.Add(Cmd.Of(e.S.Fired[i]) + " at " + Seconds(e.S.FireTimes[i]));
                    throw new JoinedInput.Stop(
                        2,
                        "partial-probe: case \""
                            + e.C.Name
                            + "\" ("
                            + group
                            + "): the probe world fired ["
                            + string.Join(", ", probed)
                            + "], the scored world ["
                            + string.Join(", ", scored)
                            + "]: judging partials perturbed the world, no probe report"
                    );
                }
            }
            return new Probe(
                group,
                e.C.Name,
                string.Join(" ", e.Reference),
                e.C,
                d.SampleRate,
                partials,
                fires.Count == 0
                    ? null
                    : new Fire(Cmd.Of(fires[0].Command), fires[0].FrameTime, fires[0].Command)
            )
            {
                GatedPartials = gatedPartials,
                MinConfidence = minConfidence,
            };
        }

        static string Seconds(double v) => v.ToString("0.000", CultureInfo.InvariantCulture) + " s";

        static string Int(long v) => v.ToString(CultureInfo.InvariantCulture);

        static string Gain(double? v) => v.HasValue ? BenchReport.Shown(v.Value) + " s" : "none";

        static string Shown(Fire f) => f == null ? "none" : f.Cmd + " at " + Seconds(f.Time);

        static string Rate(int part, int whole) =>
            Int(part)
            + "/"
            + Int(whole)
            + (
                whole == 0
                    ? " (no would-be fire)"
                    : " (" + (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %)"
            );

        static string Listed(string group, Setting s, Probe p, Fire wouldBe) =>
            "- "
            + group
            + ", "
            + s.Label
            + ", "
            + p.Name
            + (p.Negative ? " (negative)" : "")
            + ": would-be "
            + Shown(wouldBe)
            + "; final "
            + Shown(p.First);

        static string Expected(Probe p) => p.Negative ? "none" : Cmd.Of(p.Case).ToString();

        // The clips of one run, per group: clean, then each condition, each voice's clean renders
        // and the paced pass, each on its own.
        static List<(string Label, List<BenchCurves.Entry> Entries)> Groups(
            List<BenchCurves.Entry> fast,
            List<BenchCurves.Entry> conditioned,
            List<BenchVoices.Result> voices,
            JoinedInput.Manifest pacedManifest,
            Dictionary<string, JoinedInput.DumpCase> pacedByCase,
            long pace
        )
        {
            var groups = new List<(string Label, List<BenchCurves.Entry> Entries)> { ("clean", fast) };
            var byCondition = new Dictionary<string, List<BenchCurves.Entry>>(StringComparer.Ordinal);
            foreach (BenchCurves.Entry e in conditioned ?? new List<BenchCurves.Entry>())
            {
                if (!byCondition.TryGetValue(e.Condition, out List<BenchCurves.Entry> group))
                {
                    group = new List<BenchCurves.Entry>();
                    byCondition.Add(e.Condition, group);
                    groups.Add(("condition " + e.Condition, group));
                }
                group.Add(e);
            }
            foreach (BenchVoices.Result v in voices ?? new List<BenchVoices.Result>())
            {
                var clips = new List<BenchCurves.Entry>(v.Clean.Positives);
                clips.AddRange(v.Clean.Negatives);
                groups.Add(("voice " + v.Id, clips));
            }
            if (pacedByCase != null)
                groups.Add(
                    (
                        "paced " + Int(pace * 1000 / 48000) + " ms",
                        pacedManifest.Cases.ConvertAll(c => new BenchCurves.Entry
                        {
                            C = c,
                            D = pacedByCase[c.Name],
                            Reference = BenchMetrics.Reference(c.Phrase, c.Segments),
                        })
                    )
                );
            return groups;
        }

        internal static string Build(
            string report,
            List<BenchCurves.Entry> fast,
            List<BenchCurves.Entry> conditioned,
            List<BenchVoices.Result> voices,
            JoinedInput.Manifest pacedManifest,
            Dictionary<string, JoinedInput.DumpCase> pacedByCase,
            long pace,
            VoxrSlotDefinition[] slots,
            VoxrCommandDefinition[] commands,
            bool gated = false
        )
        {
            var probed = new List<(string Label, List<Probe> Probes)>();
            var costs = new List<(string Label, List<double> Off, List<double> On)>();
            foreach (var (label, entries) in Groups(fast, conditioned, voices, pacedManifest, pacedByCase, pace))
            {
                var off = new List<double>();
                var on = new List<double>();
                foreach (BenchCurves.Entry e in entries)
                {
                    if ((e.D.PartialOffNs != null) != gated)
                        throw new JoinedInput.Stop(
                            2,
                            "partial-probe: case \""
                                + e.C.Name
                                + "\" ("
                                + label
                                + "): "
                                + (gated
                                    ? "--partial-words, but the harness ran this clip without --partial-words"
                                    : "the harness ran this clip with --partial-words, but the probe is ungated")
                        );
                    if (gated)
                    {
                        off.AddRange(e.D.PartialOffNs.ConvertAll(ns => ns / 1000.0));
                        on.AddRange(e.D.PartialOnNs.ConvertAll(ns => ns / 1000.0));
                    }
                }
                probed.Add((label, entries.ConvertAll(e => Observe(label, e, slots, commands, null, gated))));
                costs.Add((label, off, on));
            }

            var sb = new StringBuilder();
            void Line(string text) => sb.Append(text).Append('\n');
            void Table(string[] header, List<string[]> rows)
            {
                Line("| " + string.Join(" | ", header) + " |");
                Line("|" + string.Concat(Array.ConvertAll(header, _ => "---|")));
                foreach (string[] row in rows)
                    Line("| " + string.Join(" | ", row) + " |");
            }

            Line("# Partial probe — R17 eager commit on partials");
            Line("");
            Line(
                "**TTS-only, provisional** (adr-0008): a TTS number can stop a change, never prove it; each rate stands beside its gain, never one score, and per group, never pooled."
            );
            Line("");
            if (gated)
            {
                Line(
                    "**Gated truth re-score** (r17-partial-words): the Gated truth tables judge each would-be fire against the clip's truth with eager condition 7, the confidence gate, run at minConfidence "
                        + MinConfidences(probed)
                        + ". adr-0009's kill rule reads them: R17 is killed if any group's gated wrong-fire rate is above ~1 %. This report rules nothing."
                );
                Line("");
                Line(
                    "**Words-on partial stream**: the harness ran with partial words on (`--partial-words`), so every partial here is vosk 0.3.45's words-on partial. Its text comes from the decoder's incrementally determinized lattice, which lags the best path the words-off stream reads: fewer partials, later, and some with other words (r17-partial-words blocked.md). The Truth tables beside the Gated truth tables judge these same words-on partials with no confidences, so the two differ by the gate alone; neither equals the words-off stream's rates."
                );
            }
            else
                Line(
                    "**Ungated truth re-score** (r17-rescore): the Truth tables judge each would-be fire against the clip's truth, but eager condition 7, the confidence gate, never ran. They do not decide R17's kill: only the gated rerun of r17-partial-words counts (adr-0009)."
                );
            Line("");
            Line("## Configuration");
            Line("");
            string[] lines = report.Split('\n');
            int at = Array.IndexOf(lines, "## Configuration");
            if (at < 0)
                throw new JoinedInput.Stop(2, "partial-probe: the report has no `## Configuration`");
            for (int i = at + 1; i < lines.Length && !lines[i].StartsWith("## ", StringComparison.Ordinal); i++)
                if (lines[i].Length > 0)
                    Line(lines[i]);
            Line("");
            Line("## Probe");
            Line("");
            Line(
                "- Question: how often a partial yields a `Commit` from the real parser's TryEagerCommit that the final path then contradicts (R17; 03-critique :238). Read-only: one more world per clip, the scored world's twin, with an observer on each delivered partial."
            );
            Line(
                "- Judged text: the staged recogniser's buffer at the partial's delivery (UtteranceBuffer.PeekText, its finals not yet flushed), then the partial's tokens; minScore and minConfidence as the staged recogniser carries them (Recogniser settings above)."
            );
            if (gated)
                Line(
                    "- Confidence gate: each partial is judged twice. Gated, TryEagerCommit is handed the judged text's word confidences: the buffer's finals' token-aligned confidences (UtteranceBuffer), then the partial's tokens, each given the `conf` of the `partial_result` word VoxrCommandParser.FillAlignedConfidence aligns to it. A token no word aligns to gets -1 (no data), which ComputeConfidence skips, and a matched span with no data at all passes the gate, exactly as the runtime treats a final. Ungated, it is handed a null array, as r17-rescore did."
                );
            else
                Line(
                    "- Confidence gate bypassed: eager condition 7 (the minConfidence gate) never runs, because the bridge's partials carry text only (vosk_bridge.cpp :143-145) and TryEagerCommit is handed a null word-confidence array; a gated rate needs word-level partials (`set_partial_words`), a bridge change out of scope."
                );
            Line(
                "- Partials judged: every non-empty one; a whitespace-only partial counts as empty, is never judged, and neither extends nor breaks a run."
            );
            Line(
                "- Settings, swept, none chosen: k=1 (no stability gate), k=2, k=3: the k-th consecutive judged partial whose Commit names the same command, a non-Commit or another command breaking the run; would-be fire at the k-th partial's audio time. T=100 ms, T=200 ms: the first judged Commit at t with no judged partial in (t, t+T] changing the verdict or the command; would-be fire at t+T."
            );
            Line(
                "- Final path: the first command event of the same world. Guard: where the clip has a scored outcome (every group but a paced one), the probe world's fires equal the scored world's in intent, slots and frame time, or the run stops."
            );
            Line(
                "- Contradiction: the would-be command differs from the final path's first fire in intent or any slot value, or the final path fires nothing, or the clip is negative (no expected intent). Rate = contradicted ÷ positive clips with a would-be fire; would-be fires on negative clips, every one a contradiction, are counted apart."
            );
            Line(
                "- Gain: the final path's command event (frame time, 1/90 s grid) minus the would-be fire's audio time, signed, over the agreeing clips; percentiles nearest-rank (of n sorted values, the p-th is the value at rank ⌈p·n/100⌉), no mean."
            );
            Line(
                "- Phrases: the distinct reference phrases among the clips in the rate's denominator; significance is counted per phrase."
            );
            Line(
                "- Truth: the clip's manifest case, its expected intent and expected slots (a negative clip has no expected intent), the truth report.md classes against. A fire is right when the bench's own class rule (JoinedScorer.Classify) scores it `correct-fire`: the expected intent, every expected slot by name and value, no extra slot."
            );
            Line(
                "- Wrong fire: a would-be fire on a positive clip that is not right: another intent, or a wrong, missing or extra slot. Wrong-fire rate = wrong ÷ positive clips with a would-be fire; would-be fires on negative clips, every one wrong, are counted apart."
            );
            Line(
                "- Wrong fires the final got right: the wrong would-be fires on clips where the final path's first fire is right, counted out of the wrong would-be fires."
            );
            Line(
                "- Rescue: a right would-be fire on a clip where the final path fired nothing or a command that is not right, counted out of the right would-be fires."
            );
            Line(
                "- Truth gain: as Gain above, over the clips where the would-be fire is right and the final path's first fire is that same command. The wrong-fire rate, the wrong fires the final got right, the rescues and the truth gain sit side by side, never combined, netted or pooled across groups."
            );
            if (voices != null && voices.Count == 0)
                Line("- voices: baseline only — Kokoro not provisioned");
            Line("");

            Line("## Groups");
            Line("");
            var summary = new List<string[]>();
            var side = new List<string>();
            foreach (var (label, probes) in probed)
            {
                List<Probe> positives = probes.FindAll(p => !p.Negative);
                int judged = 0;
                int commits = 0;
                foreach (Probe p in probes)
                    foreach (Judged j in p.Partials)
                    {
                        judged++;
                        if (j.Commit != null)
                            commits++;
                    }
                summary.Add(
                    new[]
                    {
                        label,
                        Int(positives.Count) + " (n=" + Int(Phrases(positives)) + " phrases)",
                        Int(probes.Count - positives.Count),
                        Int(judged),
                        Int(commits),
                    }
                );
                side.Add(label + " " + Int(judged));
            }
            Table(
                new[] { "Group", "Positive clips", "Negative clips", "Non-empty partials judged", "Commit verdicts" },
                summary
            );
            Line("");
            Line("Non-empty partials judged, side by side: " + string.Join("; ", side) + ".");

            if (gated)
            {
                Line("");
                Line("## Decoder cost, host-only");
                Line("");
                Line(
                    "Host-only: this machine's Windows MSVC build of the bridge, never a Quest figure. Every partial-result call the bridge made for the group's clips (padding included, delivered or not) ran twice on the same decoder state, partial words off and on, alternating which ran first. Times in µs; percentiles nearest-rank."
                );
                Line("");
                var costRows = new List<string[]>();
                foreach (var (label, off, on) in costs)
                {
                    var o = BenchAb.Percentiles(off);
                    var w = BenchAb.Percentiles(on);
                    costRows.Add(
                        new[]
                        {
                            label,
                            Int(o.N),
                            Micros(o.P50),
                            Micros(o.P90),
                            Micros(Max(off)),
                            Micros(w.P50),
                            Micros(w.P90),
                            Micros(Max(on)),
                        }
                    );
                }
                Table(
                    new[] { "Group", "Calls (n)", "Off p50", "Off p90", "Off max", "On p50", "On p90", "On max" },
                    costRows
                );
            }

            var contradicted = new List<string>();
            var wrongFires = new List<string>();
            var rescued = new List<string>();
            var gatedWrongFires = new List<string>();
            var gatedRescued = new List<string>();
            foreach (var (label, probes) in probed)
            {
                Line("");
                Line("## Rates — " + label);
                Line("");
                var rows = new List<string[]>();
                foreach (Setting s in Settings)
                {
                    var withFire = new List<Probe>();
                    var gains = new List<double>();
                    int against = 0;
                    int negatives = 0;
                    int negativeFires = 0;
                    foreach (Probe p in probes)
                    {
                        Fire w = s.WouldFire(p);
                        Class k = Classify(p, w);
                        if (k == Class.Contradiction)
                            contradicted.Add(Listed(label, s, p, w));
                        if (p.Negative)
                        {
                            negatives++;
                            if (w != null)
                                negativeFires++;
                            continue;
                        }
                        if (w == null)
                            continue;
                        withFire.Add(p);
                        if (k == Class.Contradiction)
                            against++;
                        else
                            gains.Add(p.First.Time - w.Time);
                    }
                    var g = BenchAb.Percentiles(gains);
                    rows.Add(
                        new[]
                        {
                            s.Label,
                            Rate(against, withFire.Count),
                            Int(Phrases(withFire)),
                            Gain(g.P50),
                            Gain(g.P90),
                            Int(g.N),
                            Int(negativeFires) + "/" + Int(negatives),
                        }
                    );
                }
                Table(
                    new[]
                    {
                        "Setting",
                        "Contradicted / with a would-be fire (positive clips)",
                        "Phrases in that denominator",
                        "Gain p50",
                        "Gain p90",
                        "Gain n (agreeing clips)",
                        "Negative clips: would-be fires / clips (each a contradiction)",
                    },
                    rows
                );

                Line("");
                Line("## Truth — " + label);
                Line("");
                var truthRows = new List<string[]>();
                foreach (Setting s in Settings)
                {
                    truthRows.Add(TruthRow(s, probes));
                    foreach (Probe p in probes)
                    {
                        Fire w = s.WouldFire(p);
                        Scored k = Score(p, w);
                        if (k.Truth is Truth.Wrong or Truth.NegativeFire)
                            wrongFires.Add(Listed(label, s, p, w) + "; truth " + Expected(p));
                        else if (k.Rescue)
                            rescued.Add(Listed(label, s, p, w) + "; truth " + Expected(p));
                    }
                }
                Table(TruthHeader, truthRows);

                if (gated)
                {
                    List<Probe> gatedProbes = probes.ConvertAll(p => p.Gated());
                    Line("");
                    Line("## Gated truth — " + label);
                    Line("");
                    var gatedRows = new List<string[]>();
                    foreach (Setting s in Settings)
                    {
                        gatedRows.Add(TruthRow(s, gatedProbes));
                        foreach (Probe p in gatedProbes)
                        {
                            Fire w = s.WouldFire(p);
                            Scored k = Score(p, w);
                            if (k.Truth is Truth.Wrong or Truth.NegativeFire)
                                gatedWrongFires.Add(Listed(label, s, p, w) + "; truth " + Expected(p));
                            else if (k.Rescue)
                                gatedRescued.Add(Listed(label, s, p, w) + "; truth " + Expected(p));
                        }
                    }
                    Table(TruthHeader, gatedRows);
                }
            }

            void Listing(string heading, List<string> items)
            {
                Line("");
                Line("## " + heading);
                Line("");
                if (items.Count == 0)
                    Line("- none");
                foreach (string item in items)
                    Line(item);
            }
            Listing("Contradicted clips", contradicted);
            Listing("Wrong fires", wrongFires);
            Listing("Rescues", rescued);
            if (gated)
            {
                Listing("Gated wrong fires", gatedWrongFires);
                Listing("Gated rescues", gatedRescued);
            }

            Line("");
            Line("## Log");
            Line("");
            Line(
                "One row per non-empty partial of every probed clip, in delivery order: consumed in samples and as audio time, the judged text, TryEagerCommit's verdict, and for a Commit the command Parse gives that text"
                    + (gated ? "; then the same with the gate." : ".")
            );
            Line("");
            var log = new List<string[]>();
            foreach (var (label, probes) in probed)
                foreach (Probe p in probes)
                    for (int i = 0; i < p.Partials.Count; i++)
                    {
                        Judged j = p.Partials[i];
                        var row = new List<string>
                        {
                            label,
                            p.Name,
                            Int(j.Consumed),
                            j.Time.ToString("0.000", CultureInfo.InvariantCulture),
                            j.Text,
                            j.Verdict.ToString(),
                            j.Commit == null ? "-" : j.Commit.ToString(),
                        };
                        if (gated)
                        {
                            Judged g = p.GatedPartials[i];
                            row.Add(g.Verdict.ToString());
                            row.Add(g.Commit == null ? "-" : g.Commit.ToString());
                        }
                        log.Add(row.ToArray());
                    }
            var logHeader = new List<string> { "Group", "Case", "Consumed (samples)", "Audio time (s)", "Judged text", "Verdict", "Command" };
            if (gated)
                logHeader.AddRange(new[] { "Gated verdict", "Gated command" });
            Table(logHeader.ToArray(), log);
            return sb.ToString();
        }

        static readonly string[] TruthHeader =
        {
            "Setting",
            "Wrong / with a would-be fire (positive clips)",
            "Phrases in that denominator",
            "Wrong fires the final got right",
            "Rescues (final fired nothing or not the truth)",
            "Truth gain p50",
            "Truth gain p90",
            "Truth gain n (right, final fired the same)",
            "Negative clips: would-be fires / clips (each wrong)",
        };

        static string MinConfidences(List<(string Label, List<Probe> Probes)> probed)
        {
            var seen = new SortedSet<float>();
            foreach (var (_, probes) in probed)
                foreach (Probe p in probes)
                    if (!float.IsNaN(p.MinConfidence))
                        seen.Add(p.MinConfidence);
            if (seen.Count == 0)
                return "none read (no partial judged)";
            var shown = new List<string>();
            foreach (float v in seen)
                shown.Add(v.ToString("0.00", CultureInfo.InvariantCulture));
            return string.Join(", ", shown);
        }

        static double? Max(List<double> values)
        {
            double? max = null;
            foreach (double v in values)
                if (max == null || v > max)
                    max = v;
            return max;
        }

        static string Micros(double? v) =>
            v.HasValue ? v.Value.ToString("0.0", CultureInfo.InvariantCulture) + " µs" : "none";

        static int Phrases(List<Probe> probes)
        {
            var phrases = new HashSet<string>(StringComparer.Ordinal);
            foreach (Probe p in probes)
                if (p.Phrase.Length > 0)
                    phrases.Add(p.Phrase);
            return phrases.Count;
        }

        internal static void Write(string path, string text)
        {
            File.WriteAllText(path, text, new UTF8Encoding(false));
            Console.Out.WriteLine("partial-probe: " + path);
        }

        // -------- partial-check --------

        static BenchCurves.Entry Toy(
            string name,
            bool negative,
            params (double At, bool Final, string Text)[] results
        ) => Toy(name, negative ? "" : "toy", Array.Empty<string>(), results);

        // The truth: an expected intent ("" for a negative clip) and expected slots as "name=value".
        static BenchCurves.Entry Toy(
            string name,
            string intent,
            string[] expected,
            params (double At, bool Final, string Text)[] results
        )
        {
            var d = new JoinedInput.DumpCase { Name = name, SampleRate = 48000 };
            for (int i = 0; i < results.Length; i++)
                d.Results.Add(
                    new JoinedInput.DumpResult
                    {
                        Seq = i,
                        Final = results[i].Final,
                        Consumed = (long)Math.Round(results[i].At * 48000),
                        Payload = results[i].Final
                            ? "{\"text\":\"" + results[i].Text + "\"}"
                            : "{\"partial\":\"" + results[i].Text + "\"}",
                    }
                );
            return new BenchCurves.Entry
            {
                C = new JoinedInput.ManifestCase
                {
                    Name = name,
                    ExpectedIntent = intent,
                    ExpectedSlots = Array.ConvertAll(
                        expected,
                        s => new KeyValuePair<string, string>(s.Split('=')[0], s.Split('=')[1])
                    ),
                },
                D = d,
                Reference = new[] { name },
            };
        }

        // A toy result with word confidences: a final's `result`, a partial's `partial_result`,
        // one word per token of the text, each with its conf; Confs null leaves the words out.
        static BenchCurves.Entry Worded(
            string name,
            string intent,
            params (double At, bool Final, string Text, float[] Confs)[] results
        )
        {
            BenchCurves.Entry e = Toy(
                name,
                intent,
                Array.Empty<string>(),
                Array.ConvertAll(results, r => (r.At, r.Final, r.Text))
            );
            for (int i = 0; i < results.Length; i++)
            {
                var (_, final, text, confs) = results[i];
                if (confs == null)
                    continue;
                string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var list = new List<string>();
                for (int k = 0; k < confs.Length; k++)
                    list.Add(
                        "{\"conf\":"
                            + confs[k].ToString("0.00", CultureInfo.InvariantCulture)
                            + ",\"end\":0,\"start\":0,\"word\":\""
                            + words[k]
                            + "\"}"
                    );
                string array = "[" + string.Join(",", list) + "]";
                e.D.Results[i].Payload = final
                    ? "{\"result\":" + array + ",\"text\":\"" + text + "\"}"
                    : "{\"partial\":\"" + text + "\",\"partial_result\":" + array + "}";
            }
            return e;
        }

        internal static int Check(VoxrSlotDefinition[] slots, VoxrCommandDefinition[] commands)
        {
            // The bench's `--buffer eager --window 2` stage, set on a default stage's recogniser.
            Action<VoxrCommandRecogniser> bench = c =>
            {
                c.BufferWindow = 2f;
                c.EagerFlushOnCompleteMatch = true;
            };
            Probe World(string name, bool negative, params (double, bool, string)[] results) =>
                Observe("toy", Toy(name, negative, results), slots, commands, bench);
            Setting Named(string label) => Array.Find(Settings, s => s.Label == label);
            string Classed(Probe p, string setting)
            {
                Fire w = Named(setting).WouldFire(p);
                Class k = Classify(p, w);
                return k
                    + " "
                    + Shown(w)
                    + "; final "
                    + Shown(p.First)
                    + (k == Class.Agree ? "; gain " + Gain(p.First.Time - w.Time) : "");
            }
            string Swept(Probe p) =>
                string.Join(" | ", Array.ConvertAll(Settings, s => s.Label + " " + Shown(s.WouldFire(p))));
            string Partials(Probe p) =>
                Int(p.Partials.Count)
                + " judged: "
                + string.Join(
                    " | ",
                    p.Partials.ConvertAll(j =>
                        Int(j.Consumed) + " \"" + j.Text + "\" " + j.Verdict + (j.Commit == null ? "" : " " + j.Commit)
                    )
                );

            // A partial whose text commits X, and the final fires X.
            Probe agree = World("agree", false, (0.8, false, "cease fire"), (1.0, true, "cease fire"));
            Bench.Expect(
                "1 agree",
                "A1 commits X, final fires X: agree, gain",
                Classed(agree, "k=1"),
                "Agree cease_fire() at 0.800 s; final cease_fire() at 1.000 s; gain +0.200 s"
            );

            // Commits X, the final fires another intent.
            Probe intent = World("intent", false, (0.8, false, "resume fire"), (1.0, true, "cease fire"));
            Bench.Expect(
                "2 other intent",
                "A1 commits X, final fires another intent",
                Classed(intent, "k=1"),
                "Contradiction resume_fire() at 0.800 s; final cease_fire() at 1.000 s"
            );

            // Commits X, the final fires X's intent with another slot value.
            Probe slot = World("slot", false, (0.8, false, "shoot missiles"), (1.0, true, "shoot torpedoes"));
            Bench.Expect(
                "3 other slot value",
                "A1 commits X, final fires X's intent, other slot",
                Classed(slot, "k=1"),
                "Contradiction launch_weapon(weapon=missiles) at 0.800 s; final launch_weapon(weapon=torpedoes) at 1.000 s"
            );

            // Commits X, the final fires nothing.
            Probe nothing = World("nothing", false, (0.8, false, "cease fire"), (1.0, true, ""));
            Bench.Expect(
                "4 final fires nothing",
                "A1 commits X, final fires nothing",
                Classed(nothing, "k=1"),
                "Contradiction cease_fire() at 0.800 s; final none"
            );

            // A Commit on a negative clip, though the final fires the same command.
            Probe negative = World("negative", true, (0.8, false, "cease fire"), (1.0, true, "cease fire"));
            Bench.Expect(
                "5 negative clip",
                "A1 a Commit on a negative clip",
                Classed(negative, "k=1"),
                "Contradiction cease_fire() at 0.800 s; final cease_fire() at 1.000 s"
            );

            // A partial while the buffer holds an earlier final: judged over that final's text, then the partial's.
            Probe earlier = World(
                "earlier",
                false,
                (1.0, true, "cease"),
                (1.3, false, "fire"),
                (1.5, true, "fire")
            );
            Bench.Expect(
                "6 earlier final",
                "A1 buffer's final then the partial, judged",
                Partials(earlier) + " || " + Classed(earlier, "k=1"),
                "1 judged: 62400 \"cease fire\" Commit cease_fire() || Agree cease_fire() at 1.300 s; final cease_fire() at 1.500 s; gain +0.200 s"
            );

            // Empty and whitespace-only partials are never judged.
            Probe empty = World(
                "empty",
                false,
                (0.6, false, ""),
                (0.7, false, "   "),
                (0.8, false, "cease fire"),
                (1.0, true, "cease fire")
            );
            Bench.Expect(
                "7 empty partials",
                "A1 empty partials never judged",
                Partials(empty),
                "1 judged: 38400 \"cease fire\" Commit cease_fire()"
            );

            // An empty partial between two Commits of one command neither breaks the run nor, alone, extends it.
            Probe across = World(
                "across",
                false,
                (0.7, false, "cease fire"),
                (0.75, false, ""),
                (0.8, false, "disengage"),
                (1.0, true, "disengage")
            );
            Probe lone = World(
                "lone",
                false,
                (0.7, false, "cease fire"),
                (0.75, false, ""),
                (1.0, true, "cease fire")
            );
            Bench.Expect(
                "8 empty in a run",
                "A1 k=2: an empty neither breaks nor extends",
                Shown(Named("k=2").WouldFire(across)) + " | " + Shown(Named("k=2").WouldFire(lone)),
                "cease_fire() at 0.800 s | none"
            );

            // k=2 needs two consecutive changed partials committing the same command.
            Probe consecutive = World(
                "consecutive",
                false,
                (0.5, false, "shoot missiles"),
                (0.7, false, "cease fire"),
                (0.9, false, "disengage"),
                (1.0, true, "disengage")
            );
            Bench.Expect(
                "9 k consecutive",
                "A1 k=1, 2, 3 over X, then Y twice",
                Classed(consecutive, "k=1") + " || " + Classed(consecutive, "k=2") + " || " + Classed(consecutive, "k=3"),
                "Contradiction launch_weapon(weapon=missiles) at 0.500 s; final cease_fire() at 1.000 s || Agree cease_fire() at 0.900 s; final cease_fire() at 1.000 s; gain +0.100 s || NoFire none; final cease_fire() at 1.000 s"
            );

            // A non-Commit between two Commits of one command breaks the run.
            Probe broken = World(
                "broken",
                false,
                (0.5, false, "cease fire"),
                (0.6, false, "cease fire now"),
                (0.7, false, "disengage"),
                (1.0, true, "disengage")
            );
            Bench.Expect(
                "10 k broken",
                "A1 k=2: a non-Commit between breaks the run",
                Partials(broken) + " || k=2 " + Shown(Named("k=2").WouldFire(broken)),
                "3 judged: 24000 \"cease fire\" Commit cease_fire() | 28800 \"cease fire now\" None | 33600 \"disengage\" Commit cease_fire() || k=2 none"
            );

            // The hold's window is (t, t+T]: a change exactly T later still breaks it.
            Bench.Expect(
                "11 hold boundary",
                "T=100 ms broken by a change exactly 100 ms on",
                Shown(Named("T=100 ms").WouldFire(broken)),
                "cease_fire() at 0.800 s"
            );

            // A T=200 ms hold is broken by a later partial changing the verdict inside 200 ms; T=100 ms is not.
            Probe hold = World(
                "hold",
                false,
                (0.5, false, "cease fire"),
                (0.65, false, "cease fire now"),
                (0.7, false, "cease fire"),
                (1.2, true, "cease fire")
            );
            Bench.Expect(
                "12 hold broken",
                "A1 T=200 ms broken inside 200 ms, T=100 ms held",
                Swept(hold),
                "k=1 cease_fire() at 0.500 s | k=2 none | k=3 none | T=100 ms cease_fire() at 0.600 s | T=200 ms cease_fire() at 0.900 s"
            );

            // A later partial naming the same command does not break a hold.
            Probe same = World(
                "same",
                false,
                (0.5, false, "cease fire"),
                (0.6, false, "disengage"),
                (1.0, true, "disengage")
            );
            Bench.Expect(
                "13 hold same command",
                "A1 T=200 ms held through the same command",
                Shown(Named("T=200 ms").WouldFire(same)),
                "cease_fire() at 0.700 s"
            );

            // The guard: a scored world whose fires differ from the probe world's stops the run.
            BenchCurves.Entry guarded = Toy("guard", false, (0.8, false, "cease fire"), (1.0, true, "cease fire"));
            guarded.S = new JoinedScorer.Outcome { FireTimes = Array.Empty<double>() };
            Bench.Expect(
                "14 guard",
                "fires differ from the scored world's: stop",
                Bench.Caught(() => Observe("toy", guarded, slots, commands, bench).Name),
                "stop 2: partial-probe: case \"guard\" (toy): the probe world fired [cease_fire() at 1.000 s], the scored world []: judging partials perturbed the world, no probe report"
            );

            // The truth re-score (r17-rescore): each k=1 would-be fire against the clip's truth.
            string[] none = Array.Empty<string>();
            Probe Told(string name, string intent, string[] expected, params (double, bool, string)[] results) =>
                Observe("toy", Toy(name, intent, expected, results), slots, commands, bench);
            string Truthed(Probe p)
            {
                Fire w = Named("k=1").WouldFire(p);
                Scored k = Score(p, w);
                double? gain = TruthGain(p, w);
                return k.Truth
                    + (k.FinalRight ? ", final right" : "")
                    + (k.Rescue ? ", rescue" : "")
                    + (gain.HasValue ? ", gain " + Gain(gain) : "")
                    + ": "
                    + Shown(w)
                    + "; final "
                    + Shown(p.First);
            }

            Probe right = Told(
                "right",
                "launch_weapon",
                new[] { "weapon=missiles" },
                (0.6, false, "shoot missiles"),
                (1.0, true, "shoot missiles")
            );
            Bench.Expect(
                "15 truth right",
                "A1 would-be = expected intent and slots: right",
                Truthed(right),
                "Right, final right, gain +0.400 s: launch_weapon(weapon=missiles) at 0.600 s; final launch_weapon(weapon=missiles) at 1.000 s"
            );

            Probe otherIntent = Told(
                "other intent",
                "cease_fire",
                none,
                (0.8, false, "resume fire"),
                (1.0, true, "resume fire")
            );
            Bench.Expect(
                "16 truth other intent",
                "A1 another intent: wrong",
                Truthed(otherIntent),
                "Wrong: resume_fire() at 0.800 s; final resume_fire() at 1.000 s"
            );

            Probe otherValue = Told(
                "other value",
                "launch_weapon",
                new[] { "weapon=torpedoes" },
                (0.8, false, "shoot missiles"),
                (1.0, true, "shoot missiles")
            );
            Bench.Expect(
                "17 truth other slot value",
                "A1 same intent, another slot value: wrong",
                Truthed(otherValue),
                "Wrong: launch_weapon(weapon=missiles) at 0.800 s; final launch_weapon(weapon=missiles) at 1.000 s"
            );

            Probe extraSlot = Told(
                "extra slot",
                "launch_weapon",
                none,
                (0.8, false, "shoot missiles"),
                (1.0, true, "shoot missiles")
            );
            Bench.Expect(
                "18 truth extra slot",
                "A1 same intent, an extra slot: wrong",
                Truthed(extraSlot),
                "Wrong: launch_weapon(weapon=missiles) at 0.800 s; final launch_weapon(weapon=missiles) at 1.000 s"
            );

            Probe negativeTruth = Told("negative truth", "", none, (0.8, false, "cease fire"), (1.0, true, ""));
            string[] apart = TruthRow(Named("k=1"), new List<Probe> { negativeTruth });
            Bench.Expect(
                "19 truth negative",
                "A1 a negative clip's would-be fire, counted apart",
                Truthed(negativeTruth) + " || rate " + apart[1] + "; negative " + apart[8],
                "NegativeFire: cease_fire() at 0.800 s; final none || rate 0/0 (no would-be fire); negative 1/1"
            );

            Probe rescueNothing = Told(
                "rescue nothing",
                "cease_fire",
                none,
                (0.8, false, "cease fire"),
                (1.0, true, "")
            );
            Bench.Expect(
                "20 rescue, final nothing",
                "A1 right would-be, final fires nothing: rescue",
                Truthed(rescueNothing),
                "Right, rescue: cease_fire() at 0.800 s; final none"
            );

            Probe rescueOther = Told(
                "rescue other",
                "cease_fire",
                none,
                (0.8, false, "cease fire"),
                (1.0, true, "resume fire")
            );
            Bench.Expect(
                "21 rescue, final other",
                "A1 right would-be, final fires another: rescue",
                Truthed(rescueOther),
                "Right, rescue: cease_fire() at 0.800 s; final resume_fire() at 1.000 s"
            );

            Probe wrongFinalRight = Told(
                "wrong final right",
                "cease_fire",
                none,
                (0.8, false, "resume fire"),
                (1.0, true, "cease fire")
            );
            Bench.Expect(
                "22 wrong, final right",
                "A1 wrong would-be, final fires the truth",
                Truthed(wrongFinalRight),
                "Wrong, final right: resume_fire() at 0.800 s; final cease_fire() at 1.000 s"
            );

            Probe rightGain = Told(
                "right gain",
                "cease_fire",
                none,
                (0.8, false, "cease fire"),
                (1.0, true, "cease fire")
            );
            Bench.Expect(
                "23 right, in the gain",
                "A1 right would-be, final fires the same: gain",
                Truthed(rightGain),
                "Right, final right, gain +0.200 s: cease_fire() at 0.800 s; final cease_fire() at 1.000 s"
            );

            // No would-be fire: silent stays out of the rate's denominator, quiet counts as a negative clip.
            Probe silent = Told("silent", "cease_fire", none, (1.0, true, "cease fire"));
            Probe quiet = Told("quiet", "", none, (1.0, true, ""));
            Bench.Expect(
                "24 truth row",
                "A1 a Truth row over a toy group, side by side",
                string.Join(
                    " | ",
                    TruthRow(
                        Named("k=1"),
                        new List<Probe> { right, otherIntent, negativeTruth, rescueNothing, wrongFinalRight, rightGain, silent, quiet }
                    )
                ),
                "k=1 | 2/5 (40.0 %) | 5 | 1 of 2 wrong would-be fires | 1 of 3 right would-be fires | +0.200 s | +0.400 s | 2 | 1/2"
            );

            // The gate (r17-partial-words): each partial judged twice, with its word confidences and without.
            Probe Gate(string name, string intent, params (double, bool, string, float[])[] results) =>
                Observe("toy", Worded(name, intent, results), slots, commands, bench, gated: true);
            string Both(Probe p) =>
                "minConfidence "
                + p.MinConfidence.ToString("0.00", CultureInfo.InvariantCulture)
                + "; ungated "
                + string.Join(" | ", p.Partials.ConvertAll(j => j.Verdict + (j.Commit == null ? "" : " " + j.Commit)))
                + "; gated "
                + string.Join(" | ", p.GatedPartials.ConvertAll(j => j.Verdict + (j.Commit == null ? "" : " " + j.Commit)));
            string Aligned(float[] buffer, int buffered, string text, params (string Word, float Conf)[] words) =>
                string.Join(
                    " ",
                    Array.ConvertAll(
                        Confidences(
                            buffer,
                            buffered,
                            text.Split(' '),
                            Array.ConvertAll(words, w => new VoxrWord(w.Word, w.Conf, 0f, 0f))
                        ),
                        c => c.ToString("0.00", CultureInfo.InvariantCulture)
                    )
                );

            Probe above = Gate(
                "gate above",
                "cease_fire",
                (0.8, false, "cease fire", new[] { 0.9f, 0.8f }),
                (1.0, true, "cease fire", new[] { 0.9f, 0.8f })
            );
            Bench.Expect(
                "25 gate, every conf above",
                "A6 every confidence at or above minConfidence: Commit",
                Both(above),
                "minConfidence 0.40; ungated Commit cease_fire(); gated Commit cease_fire()"
            );

            Probe below = Gate(
                "gate below",
                "cease_fire",
                (0.8, false, "cease fire", new[] { 0.9f, 0.2f }),
                (1.0, true, "cease fire", new[] { 0.9f, 0.8f })
            );
            Bench.Expect(
                "26 gate, one conf below",
                "A6 one word below minConfidence: no Commit, gated only",
                Both(below) + " || gated k=1 " + Shown(Named("k=1").WouldFire(below.Gated())),
                "minConfidence 0.40; ungated Commit cease_fire(); gated None || gated k=1 none"
            );

            Probe bufferLow = Gate(
                "buffer low",
                "cease_fire",
                (1.0, true, "cease", new[] { 0.3f }),
                (1.3, false, "fire", new[] { 0.9f }),
                (1.5, true, "fire", new[] { 0.9f })
            );
            Probe bufferHigh = Gate(
                "buffer high",
                "cease_fire",
                (1.0, true, "cease", new[] { 0.9f }),
                (1.3, false, "fire", new[] { 0.9f }),
                (1.5, true, "fire", new[] { 0.9f })
            );
            Bench.Expect(
                "27 buffer then partial",
                "A6 the buffer's final conf, then the partial's, token for token",
                Both(bufferLow) + " || " + Both(bufferHigh) + " || " + Aligned(new[] { 0.3f }, 1, "cease fire", ("fire", 0.9f)),
                "minConfidence 0.40; ungated Commit cease_fire(); gated None || minConfidence 0.40; ungated Commit cease_fire(); gated Commit cease_fire() || 0.30 0.90"
            );

            Probe unaligned = Gate(
                "unaligned",
                "cease_fire",
                (0.8, false, "cease fire", null),
                (1.0, true, "cease fire", new[] { 0.9f, 0.8f })
            );
            Bench.Expect(
                "28 no confidence",
                "A6 a token no word aligns to gets -1; a span with none passes",
                Aligned(new float[0], 0, "cease fire", ("fire", 0.2f))
                    + " | "
                    + Aligned(new float[0], 0, "cease fire")
                    + " | "
                    + Aligned(new float[0], 0, "cease fire", ("cease", 0.9f), ("hold", 0.1f), ("fire", 0.8f))
                    + " || "
                    + Both(unaligned),
                "-1.00 0.20 | -1.00 -1.00 | 0.90 0.80 || minConfidence 0.40; ungated Commit cease_fire(); gated Commit cease_fire()"
            );

            Probe plain = Observe(
                "toy",
                Worded(
                    "gate below",
                    "cease_fire",
                    (0.8, false, "cease fire", new[] { 0.9f, 0.2f }),
                    (1.0, true, "cease fire", new[] { 0.9f, 0.8f })
                ),
                slots,
                commands,
                bench
            );
            Bench.Expect(
                "29 ungated row unchanged",
                "A6 the ungated row of a gated world is r17-rescore's row",
                string.Join(" | ", TruthRow(Named("k=1"), new List<Probe> { below }))
                    + " || "
                    + string.Join(" | ", TruthRow(Named("k=1"), new List<Probe> { plain }))
                    + " || gated "
                    + string.Join(" | ", TruthRow(Named("k=1"), new List<Probe> { below.Gated() })),
                "k=1 | 0/1 (0.0 %) | 1 | 0 of 0 wrong would-be fires | 0 of 1 right would-be fires | +0.200 s | +0.200 s | 1 | 0/0"
                    + " || k=1 | 0/1 (0.0 %) | 1 | 0 of 0 wrong would-be fires | 0 of 1 right would-be fires | +0.200 s | +0.200 s | 1 | 0/0"
                    + " || gated k=1 | 0/0 (no would-be fire) | 0 | 0 of 0 wrong would-be fires | 0 of 0 right would-be fires | none | none | 0 | 0/0"
            );

            Console.WriteLine(
                $"{Bench.checks - Bench.failures}/{Bench.checks} partial-probe checks verified against known-value toys."
            );
            return Bench.failures == 0 ? 0 : 1;
        }
    }
}
