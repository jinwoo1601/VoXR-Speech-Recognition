// ============================================================================
// Purpose:  The desktop driver: runs the recorder's Core through whole sessions
//           with no Unity, one case per Run proof (A3 store, A4 sample-exact, A5
//           grammar, A6 order, A7 retake, A8 silence, A11 liveness, A12
//           condition), and prints ok or FAIL per check and PASS per case
// Layer:    Planning.R5RecorderScene.Driver
// Owns:     Program (static class)
// Depends:  Support (Ctx, Feeder, Takes, Written, Wav, Files); R5Recorder Core
// ============================================================================
// Run from the tree root:
//   dotnet run --project "Planning~/features/r5-recorder-scene/recorder/driver/R5Driver.csproj" \
//     --artifacts-path .scratch/r5-recorder-driver -- [--out .scratch/r5-recorder] [case ...]
// It writes only under --out, which must lie under .scratch/, and exits 1 on any FAIL.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using R5Recorder;

namespace R5Driver
{
    static class Program
    {
        static readonly (string Name, Action<Ctx> Run)[] Cases =
        {
            ("store", Store),
            ("sample-exact", SampleExact),
            ("grammar", Grammar),
            ("order", Order),
            ("retake", Retake),
            ("silence", Silence),
            ("liveness", Liveness),
            ("condition", Conditions),
        };

        static int Main(string[] args)
        {
            string output = Path.Combine(".scratch", "r5-recorder");
            var only = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--out" && i + 1 < args.Length)
                    output = args[++i];
                else
                    only.Add(args[i]);
            }
            string full = Path.GetFullPath(output);
            if (!full.Replace('\\', '/').Contains("/.scratch/"))
            {
                Console.Error.WriteLine($"R5Driver: --out {output} is not under .scratch/");
                return 2;
            }
            if (!File.Exists(Path.Combine("Tests~", "Fixtures", "prompts-pilot.json")))
            {
                Console.Error.WriteLine("R5Driver: run from the tree root");
                return 2;
            }
            foreach (string name in new[] { "store", "cases", "retake-before", "retake-after", "a4" })
                if (Directory.Exists(Path.Combine(full, name)))
                    Directory.Delete(Path.Combine(full, name), true);
            Directory.CreateDirectory(full);

            var x = new Ctx(Directory.GetCurrentDirectory(), full);
            bool failed = false;
            foreach (var (name, run) in Cases)
            {
                if (only.Count > 0 && !only.Contains(name))
                    continue;
                x.Case = name;
                x.Failures = 0;
                try
                {
                    run(x);
                }
                catch (CaseFailure e)
                {
                    x.Check(false, e.Message);
                }
                catch (Exception e)
                {
                    x.Check(false, "threw " + e);
                }
                Console.WriteLine(x.Failures == 0 ? $"PASS {name}" : $"FAIL {name}: {x.Failures} check(s) failed");
                failed |= x.Failures > 0;
            }
            return failed ? 1 : 0;
        }

        // A3: S01's pilot quiet session over all 16 prompts, each take its TTS fixture
        // over the floor: one Redo, one tap overflow then the prompt again, and the
        // last prompt left with no ok take.
        static void Store(Ctx x)
        {
            string sessions = Path.Combine(x.Out, "store", "sessions");
            RecorderSession s = x.Start(sessions, new SessionSetup("S01", Condition.Quiet, Phase.Pilot, 1));
            var f = new Feeder(101);
            Takes.Enroll(x, s, f);

            var presented = new List<string>();
            string redone = null, overflowed = null, missing = null;
            while (s.Stage != Stage.Finished)
            {
                SessionView v = s.View;
                if (v.PromptNumber == v.PromptCount)
                {
                    missing = v.PromptId;
                    Ctx.Must(s.End(), "End");
                    break;
                }
                presented.Add(v.PromptId);
                Takes.Record(s, f, x.Speech(v.PromptId));
                if (v.PromptNumber == 2 && v.TakeNumber == 1)
                {
                    redone = v.PromptId;
                    Ctx.Must(s.Redo("misread"), "Redo misread");
                }
                else if (v.PromptNumber == 4 && v.TakeNumber == 1)
                {
                    overflowed = v.PromptId;
                    Ctx.Must(s.SetCaptureFlags(true, false), "SetCaptureFlags");
                    Ctx.Must(s.Keep(), "Keep");
                }
                else
                {
                    Ctx.Must(s.Keep(), "Keep");
                }
            }
            x.StoreSession = s;
            x.StorePresented = presented;

            var w = new Written(s.Folder);
            x.Check(w.Wavs.Length == 17 && w.Records.Count == 17,
                "17 take files and 17 take records (15 prompts, one Redo, one overflow retake)",
                $"{w.Wavs.Length} WAVs, {w.Records.Count} records");
            var redo = w.TakesOf(redone);
            x.Check(redo.Count == 2 && (string)redo[0]["status"] == "redo" && (string)redo[0]["reason"] == "misread"
                    && (string)redo[1]["status"] == "ok",
                $"{redone}: take 1 redo misread, take 2 ok");
            var over = w.TakesOf(overflowed);
            x.Check(over.Count == 2 && (bool)over[0]["tapOverflow"] && (string)over[0]["status"] == "ok"
                    && !(bool)over[1]["tapOverflow"],
                $"{overflowed}: take 1 ok with tapOverflow, presented again, take 2 clean");
            x.Check(w.TakesOf(missing).Count == 0, $"{missing}: no take");
            x.Check(w.Records.All(r => r["gameAudio"] == null && (bool)r["atFloor"] == false && r["cut"] == null),
                "every record: gameAudio null, atFloor false, cut null");
            Console.WriteLine($"  store: {s.Folder}");
            Console.WriteLine($"missing prompt: S01 quiet {missing}");
        }

        // A4: a crafted float stream, samples beyond ±1.0 included, fed as one take.
        static void SampleExact(Ctx x)
        {
            RecorderSession s = x.Start(x.CasesRoot, new SessionSetup("S04", Condition.Quiet, Phase.Pilot, 1));
            var floor = new Feeder(404);
            Takes.Enroll(x, s, floor);

            var stream = new float[200000];
            for (int i = 0; i < stream.Length; i++)
                stream[i] = (float)(1.25 * Math.Sin(2 * Math.PI * 440 * i / 48000.0) + 0.01 * Math.Sin(i * 0.37));
            float[] edges = { 1f, -1f, 1.0000001f, -1.0000001f, 0.5f, -0.5f, 2f, -3f, 1e-7f, -1e-7f, 0.99999f, 0f };
            for (int k = 0; k < edges.Length; k++)
            {
                stream[100 + k] = edges[k];
                stream[50000 + k] = edges[k];
                stream[110000 + k] = edges[k];
            }

            Ctx.Must(s.BeginTake(), "BeginTake");
            var f = new Feeder(0, addNoise: false);
            string prompt = s.View.PromptId;
            int cue = -1, press = -1, at = 0;
            var chunks = new[] { 480, 1024, 333, 4096, 77, 2048, 911, 8192 };
            for (int c = 0; s.Stage != Stage.Review; c++)
            {
                if (at >= stream.Length)
                    throw new CaseFailure("the stream ran out before the take completed");
                if (cue < 0 && s.CueDue)
                {
                    cue = at;
                    Ctx.Must(s.MarkCue(), "MarkCue");
                }
                if (cue >= 0 && press < 0 && at >= 70000)
                {
                    press = at;
                    Ctx.Must(s.PressDone(), "PressDone");
                }
                int n = Math.Min(chunks[c % chunks.Length], stream.Length - at);
                s.Feed(stream.Skip(at).Take(n).ToArray(), n);
                at += n;
            }
            Ctx.Must(s.Keep(), "Keep");

            var w = new Written(s.Folder);
            var r = w.Take(prompt, 1);
            string file = (string)r["file"];
            Wav wav = Wav.ReadPcm16(Path.Combine(s.Folder, file));
            int samples = Written.Int(r, "samples");
            int mismatches = 0, beyond = 0;
            for (int i = 0; i < wav.Samples.Length && i < stream.Length; i++)
            {
                double clamped = Math.Clamp((double)stream[i], -1.0, 1.0);
                if (wav.Samples[i] != (short)Math.Round(clamped * 32767, MidpointRounding.ToEven))
                    mismatches++;
                if (Math.Abs(stream[i]) > 1f)
                    beyond++;
            }
            x.Check(wav.Rate == 48000 && wav.Channels == 1 && wav.Bits == 16, "the WAV is 48 kHz mono 16-bit PCM");
            x.Check(mismatches == 0, $"all {wav.Samples.Length} WAV samples equal round(clamp(x, -1, 1) x 32767)",
                $"{mismatches} differ");
            x.Check(Written.Int(r, "clipped") == beyond && beyond > 0,
                $"clipped {Written.Int(r, "clipped")} equals the {beyond} samples beyond ±1.0 in the take");
            x.Check(Written.Int(r, "cue") == cue && Written.Int(r, "done") == press,
                $"cue {Written.Int(r, "cue")} and done {Written.Int(r, "done")} equal the fed cue {cue} and press {press}");
            x.Check(cue >= 24000, $"{cue} samples (>= 24000, 0.5 s) precede the cue");
            x.Check(samples - press == 48000, $"exactly {samples - press} samples (48000, 1.0 s) follow done");
            x.Check(samples == wav.Samples.Length, $"samples {samples} equals the WAV's {wav.Samples.Length}");

            byte[] nan = TakeEncoder.Encode(new[] { float.NaN, 0.25f }, 2, out int nanClipped);
            x.Check(nanClipped == 1 && nan[44] == 0 && nan[45] == 0, "NaN writes 0 and counts as clamped");

            string dir = Path.Combine(x.Out, "a4");
            Directory.CreateDirectory(dir);
            var bytes = new byte[stream.Length * 4];
            Buffer.BlockCopy(stream, 0, bytes, 0, bytes.Length);
            File.WriteAllBytes(Path.Combine(dir, "stream.f32"), bytes);
            File.WriteAllText(Path.Combine(dir, "positions.json"),
                $"{{\"wav\": {Json.Quote(Path.Combine(s.Folder, file).Replace('\\', '/'))}, \"cue\": {cue}, \"press\": {press}}}\n");
        }

        // A5: the grammar the live decode is given, against the pin.
        static void Grammar(Ctx x)
        {
            var pinned = (List<object>)((Dictionary<string, object>)Json.Parse(x.ExpectationsText))["grammar"];
            var given = (List<object>)Json.Parse(x.Grammar.JsonText);
            int same = pinned.Count == given.Count ? pinned.Zip(given).Count(p => (string)p.First == (string)p.Second) : -1;
            if (same == pinned.Count)
                Console.WriteLine($"grammar matches pin ({pinned.Count} entries)");
            x.Check(same == pinned.Count, "the grammar given to the bridge equals the pin entry for entry",
                $"{given.Count} entries given, {pinned.Count} pinned, {same} equal");

            var w = new Written(x.StoreSession.Folder);
            string grammarSha = Files.Sha256(Encoding.UTF8.GetBytes(x.Grammar.JsonText));
            x.Check((string)w.Header["grammarSha256"] == grammarSha,
                $"the header's grammarSha256 {grammarSha} is the SHA-256 of that JSON text");
            byte[] lf = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(x.PromptFileBytes).Replace("\r\n", "\n"));
            x.Check((string)w.Header["promptsSha256"] == Files.Sha256(lf),
                "the header's promptsSha256 is the prompt file's SHA-256 with CRLF replaced by LF");

            x.Check(PinnedGrammar.FromJsonText(x.Grammar.JsonText).Sha256 == x.Grammar.Sha256
                    && PromptList.FromText(x.Prompts.Text).Sha256 == x.Prompts.Sha256,
                "the embedded texts parse back to the same hashes (the device's self-check)");
            bool refused;
            try
            {
                PinnedGrammar.FromJsonText(x.Grammar.JsonText.Replace(", ", ","));
                refused = false;
            }
            catch (FormatException)
            {
                refused = true;
            }
            x.Check(refused, "a grammar text re-serialised in another form is refused");

            File.WriteAllBytes(Path.Combine(x.Out, "grammar.json"), Encoding.UTF8.GetBytes(x.Grammar.JsonText));
            Console.WriteLine($"  grammar text given to the bridge: {Path.Combine(x.Out, "grammar.json")}");
        }

        // A6: the seeded order.
        static void Order(Ctx x)
        {
            string[] Ids(IReadOnlyList<Prompt> order) => order.Select(p => p.Id).ToArray();
            int seed = PromptOrder.SeedFor("S01");
            string[] first = Ids(PromptOrder.Shuffle(x.Prompts.Prompts, seed));
            string[] again = Ids(PromptOrder.Shuffle(x.Prompts.Prompts, seed));
            var all = x.Prompts.Prompts.Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal);
            x.Check(first.OrderBy(i => i, StringComparer.Ordinal).SequenceEqual(all),
                "S01's order holds every prompt of the list exactly once");
            x.Check(first.SequenceEqual(again), "the same speaker and seed give the same order");

            var w = new Written(x.StoreSession.Folder);
            x.Check(Convert.ToInt64(w.Header["seed"]) == seed && x.StoreSession.Seed == seed,
                $"the header's seed {w.Header["seed"]} is S01's seed");
            x.Check(Ids(x.StoreSession.Order).SequenceEqual(first), "the S01 session presents S01's order");
            var collapsed = x.StorePresented.Where((id, i) => i == 0 || x.StorePresented[i - 1] != id).ToList();
            x.Check(collapsed.SequenceEqual(first.Take(collapsed.Count)) && collapsed.Count == 15
                    && collapsed.Distinct().Count() == 15,
                "S01's store session presented each prompt once, in order, retakes aside, until it ended at the 16th");

            var orders = Enumerable.Range(1, 10).Select(n => $"S{n:00}")
                .ToDictionary(sp => sp, sp => string.Join(",", Ids(PromptOrder.Shuffle(x.Prompts.Prompts,
                    PromptOrder.SeedFor(sp)))));
            x.Check(orders.Values.Distinct().Count() == 10, "S01 to S10 get ten different orders");
            Console.WriteLine($"  S01 starts {string.Join(", ", first.Take(3))}; " +
                              $"S02 starts {string.Join(", ", orders["S02"].Split(',').Take(3))}");

            RecorderSession s = x.Start(x.CasesRoot, new SessionSetup("S07", Condition.Quiet, Phase.Pilot, 1));
            var f = new Feeder(707);
            Takes.Enroll(x, s, f);
            var presented = new List<string>();
            while (s.Stage == Stage.Ready)
            {
                presented.Add(s.View.PromptId);
                Takes.Short(s, f);
                Ctx.Must(s.Keep(), "Keep");
            }
            x.Check(s.Stage == Stage.Finished && presented.SequenceEqual(Ids(s.Order)) && presented.Count == 16,
                "S07's session with every take kept presented all 16 prompts once each, in its order, and finished");
        }

        // A7: retakes, invalid reasons, overflow and interruption.
        static void Retake(Ctx x)
        {
            var setup = new SessionSetup("S02", Condition.Quiet, Phase.Pilot, 1);
            RecorderSession s = x.Start(x.CasesRoot, setup);
            var f = new Feeder(202);
            Takes.Enroll(x, s, f);

            string p1 = s.View.PromptId;
            Takes.Short(s, f);
            int files = Files.Snapshot(s.Folder).Count;
            var invalid = new[] { "bad-reason", "Misread", "", null, "interrupted " };
            bool anyAccepted = invalid.Any(s.Redo);
            x.Check(!anyAccepted && s.Stage == Stage.Review && Files.Snapshot(s.Folder).Count == files,
                "Redo refuses 'bad-reason', 'Misread', '', null and 'interrupted ' and writes nothing");
            Ctx.Must(s.Redo("misread"), "Redo misread");
            x.Check(s.View.PromptId == p1 && s.View.TakeNumber == 2, $"{p1} is presented again as take 2");

            // The listing proof: around take 2's Redo, with take 1's file already there.
            Takes.Short(s, f);
            var before = Files.Snapshot(s.Folder);
            Files.CopyFolder(s.Folder, Path.Combine(x.Out, "retake-before", setup.SessionId));
            Ctx.Must(s.Redo("cough-or-noise"), "Redo cough-or-noise");
            Files.CopyFolder(s.Folder, Path.Combine(x.Out, "retake-after", setup.SessionId));
            var after = Files.Snapshot(s.Folder);
            bool kept = before.All(b => after.TryGetValue(b.Key, out byte[] a)
                && (b.Key.EndsWith(".wav") ? a.SequenceEqual(b.Value) : a.Take(b.Value.Length).SequenceEqual(b.Value)));
            var added = after.Keys.Except(before.Keys).ToList();
            x.Check(kept && before.ContainsKey($"{setup.SessionId}_{p1}_t1.wav") && added.Count == 1
                    && added[0] == $"{setup.SessionId}_{p1}_t2.wav",
                "across take 2's Redo, take 1's file and every other file stay (log and list only appended), "
                + "and only take 2's file is added",
                $"added {string.Join(", ", added)}");

            foreach (string reason in new[] { "spoke-before-cue", "interrupted" })
            {
                Takes.Short(s, f);
                Ctx.Must(s.Redo(reason), "Redo " + reason);
            }
            Takes.Short(s, f);
            Ctx.Must(s.Keep(), "Keep");
            var w = new Written(s.Folder);
            var p1Takes = w.TakesOf(p1);
            x.Check(p1Takes.Select(r => Written.Int(r, "take")).SequenceEqual(new[] { 1, 2, 3, 4, 5 })
                    && p1Takes.Select(r => (string)r["reason"]).SequenceEqual(new[]
                        { "misread", "cough-or-noise", "spoke-before-cue", "interrupted", null }),
                $"{p1}: takes 1 to 5, the four redo reasons then ok, each in its own file");

            string p2 = s.View.PromptId;
            x.Check(p2 != p1, "after Keep the next prompt is presented");
            Takes.Short(s, f);
            Ctx.Must(s.SetCaptureFlags(true, false), "SetCaptureFlags tap");
            Ctx.Must(s.Keep(), "Keep");
            bool againAfterTap = s.View.PromptId == p2 && s.View.TakeNumber == 2;
            Takes.Short(s, f);
            Ctx.Must(s.SetCaptureFlags(false, true), "SetCaptureFlags ring");
            Ctx.Must(s.Keep(), "Keep");
            bool againAfterRing = s.View.PromptId == p2 && s.View.TakeNumber == 3;
            Takes.Short(s, f);
            Ctx.Must(s.Keep(), "Keep");
            w = new Written(s.Folder);
            x.Check(againAfterTap && againAfterRing && (bool)w.Take(p2, 1)["tapOverflow"]
                    && (bool)w.Take(p2, 2)["ringOverflow"] && !(bool)w.Take(p2, 3)["tapOverflow"]
                    && !(bool)w.Take(p2, 3)["ringOverflow"],
                $"{p2}: a tapOverflow take and a ringOverflow take are logged with their flag, and the prompt is presented again each time");

            string po = s.View.PromptId;
            Ctx.Must(s.BeginTake(), "BeginTake");
            f.Fed = 0;
            while (!s.CueDue)
                f.FeedChunk(s);
            int cueO = f.Fed;
            Ctx.Must(s.MarkCue(), "MarkCue");
            f.FeedNoise(s, 4800);
            int overAt = f.Fed;
            bool cleanRefused = !s.EndAtOverflow();
            Ctx.Must(s.SetCaptureFlags(true, false), "SetCaptureFlags tap");
            Ctx.Must(s.EndAtOverflow(), "EndAtOverflow while speaking");
            bool reviewFlagged = s.Stage == Stage.Review && s.View.TapOverflow;
            Ctx.Must(s.Keep(), "Keep");
            var ro = new Written(s.Folder).Take(po, 1);
            x.Check(cleanRefused && reviewFlagged && ro != null && (string)ro["status"] == "ok" && (bool)ro["tapOverflow"]
                    && Written.Int(ro, "cut") == overAt && Written.Int(ro, "samples") == overAt
                    && Written.Int(ro, "done") == overAt && Written.Int(ro, "cue") == cueO,
                $"a tap overflow while speaking ends the take in review with its flag; Keep logs it with cut = samples = done = {overAt}, cue {cueO}");
            x.Check(s.Stage == Stage.Ready && s.View.PromptId == po && s.View.TakeNumber == 2,
                $"{po} is presented again after the overflowed take");

            int wavsO = new Written(s.Folder).Wavs.Length;
            Ctx.Must(s.BeginTake(), "BeginTake");
            f.FeedNoise(s, 1);
            Ctx.Must(s.SetCaptureFlags(true, false), "SetCaptureFlags tap");
            Ctx.Must(s.EndAtOverflow(), "EndAtOverflow after 1 sample");
            x.Check(s.Stage == Stage.Ready && new Written(s.Folder).Wavs.Length == wavsO && s.View.PromptId == po
                    && s.View.TakeNumber == 2,
                "a tap overflow with under 2 samples writes nothing, and the prompt keeps its next take number");
            Takes.Short(s, f);
            Ctx.Must(s.Keep(), "Keep");

            string p3 = s.View.PromptId;
            Ctx.Must(s.BeginTake(), "BeginTake");
            f.Fed = 0;
            while (!s.CueDue)
                f.FeedChunk(s);
            int cue = f.Fed;
            Ctx.Must(s.MarkCue(), "MarkCue");
            f.FeedNoise(s, 4800);
            int cutSpeaking = f.Fed;
            Ctx.Must(s.Interrupt(), "Interrupt while speaking");
            var r1 = new Written(s.Folder).Take(p3, 1);
            x.Check(r1 != null && (string)r1["status"] == "redo" && (string)r1["reason"] == "interrupted"
                    && Written.Int(r1, "cut") == cutSpeaking && Written.Int(r1, "samples") == cutSpeaking
                    && Written.Int(r1, "done") == cutSpeaking && Written.Int(r1, "cue") == cue,
                $"cut while speaking: redo interrupted, cut = samples = done = {cutSpeaking}, cue {cue}");
            x.Check(s.Stage == Stage.Ready && s.View.PromptId == p3 && s.View.TakeNumber == 2,
                $"{p3} is presented again after the cut");

            Ctx.Must(s.BeginTake(), "BeginTake");
            f.Fed = 0;
            f.FeedNoise(s, 10000);
            Ctx.Must(s.Interrupt(), "Interrupt in the lead");
            var r2 = new Written(s.Folder).Take(p3, 2);
            x.Check(r2 != null && Written.Int(r2, "cut") == 10000 && Written.Int(r2, "done") == 10000
                    && Written.Int(r2, "cue") == 9999,
                "cut in the lead, before any cue: done = cut = 10000, cue = cut - 1");

            int wavs = new Written(s.Folder).Wavs.Length;
            Ctx.Must(s.BeginTake(), "BeginTake");
            f.FeedNoise(s, 1);
            Ctx.Must(s.Interrupt(), "Interrupt after 1 sample");
            Ctx.Must(s.BeginTake(), "BeginTake");
            Ctx.Must(s.Interrupt(), "Interrupt after 0 samples");
            x.Check(new Written(s.Folder).Wavs.Length == wavs && s.View.PromptId == p3 && s.View.TakeNumber == 3,
                "a cut with under 2 samples writes nothing, and the prompt keeps its next take number");

            Ctx.Must(s.BeginTake(), "BeginTake");
            f.Fed = 0;
            while (!s.CueDue)
                f.FeedChunk(s);
            int cue3 = f.Fed;
            Ctx.Must(s.MarkCue(), "MarkCue");
            f.FeedNoise(s, 4800);
            int press = f.Fed;
            Ctx.Must(s.PressDone(), "PressDone");
            f.FeedNoise(s, 20000);
            int cutTail = f.Fed;
            Ctx.Must(s.Interrupt(), "Interrupt in the tail");
            var r3 = new Written(s.Folder).Take(p3, 3);
            x.Check(r3 != null && Written.Int(r3, "done") == press && Written.Int(r3, "samples") == cutTail
                    && Written.Int(r3, "cut") == cutTail && Written.Int(r3, "cue") == cue3,
                $"cut in the tail: done is the press {press}, samples = cut = {cutTail}");

            Takes.Short(s, f);
            bool reviewKept = !s.Interrupt() && s.Stage == Stage.Review;
            Ctx.Must(s.Keep(), "Keep after an interrupt during review");
            var r4 = new Written(s.Folder).Take(p3, 4);
            x.Check(reviewKept && r4 != null && (string)r4["status"] == "ok" && r4["cut"] == null,
                "an interrupt during review keeps the pending take; Keep then writes it ok");

            Ctx.Must(s.BeginTake(), "BeginTake");
            bool endInTake = s.End();
            Ctx.Must(s.Interrupt(), "Interrupt");
            x.Check(!endInTake && s.End() && s.Stage == Stage.Finished,
                "End is refused during a take and accepted between takes");

            var final = Files.Snapshot(s.Folder);
            bool restart = RecorderSession.TryStart(x.CasesRoot, setup, x.Device, x.Prompts, x.Grammar, Ctx.Started,
                out _, out string refusal);
            var untouched = Files.Snapshot(s.Folder);
            x.Check(!restart && untouched.Count == final.Count
                    && final.All(kv => untouched.TryGetValue(kv.Key, out byte[] b) && b.SequenceEqual(kv.Value)),
                $"starting {setup.SessionId} again is refused and its folder is untouched: {refusal}");

            w = new Written(s.Folder);
            bool numbered = w.Records.GroupBy(r => (string)r["prompt"]).All(g =>
                g.Select(r => Written.Int(r, "take")).SequenceEqual(Enumerable.Range(1, g.Count())));
            bool named = w.Records.Select(r => (string)r["file"]).OrderBy(n => n, StringComparer.Ordinal)
                .SequenceEqual(w.Wavs);
            x.Check(numbered && named, $"{w.Records.Count} takes: numbers count up from 1 per prompt, one file per record, none missing");
        }

        // A8: the silence prompt's fixed window and the split prompt's lines.
        static void Silence(Ctx x)
        {
            RecorderSession s = x.Start(x.CasesRoot, new SessionSetup("S03", Condition.Quiet, Phase.Pilot, 1));
            var f = new Feeder(303);
            Takes.Enroll(x, s, f);
            bool silenceDone = false, splitDone = false;
            while (s.Stage == Stage.Ready && !(silenceDone && splitDone))
            {
                SessionView v = s.View;
                if (v.PromptKind == PromptKind.Silence)
                {
                    Ctx.Must(s.BeginTake(), "BeginTake");
                    f.Fed = 0;
                    while (!s.CueDue)
                        f.FeedChunk(s);
                    int cue = f.Fed;
                    Ctx.Must(s.MarkCue(), "MarkCue");
                    x.Check(s.View.PromptLines.SequenceEqual(new[] { "Stay silent" }), "the silence prompt shows 'Stay silent'");
                    f.FeedNoise(s, 4800);
                    x.Check(!s.PressDone(), "the silence prompt takes no Done press");
                    while (s.Stage != Stage.Review)
                        f.FeedChunk(s);
                    Ctx.Must(s.Keep(), "Keep");
                    var r = new Written(s.Folder).Take(v.PromptId, 1);
                    int done = Written.Int(r, "done"), samples = Written.Int(r, "samples");
                    x.Check(Written.Int(r, "cue") == cue && done == cue + 3 * 48000 && samples - done == 48000,
                        $"silence: cue {cue}, done {done} = cue + 3.0 s x 48000, then a tail of {samples - done} samples");
                    silenceDone = true;
                }
                else if (v.PromptKind == PromptKind.Split)
                {
                    Ctx.Must(s.BeginTake(), "BeginTake");
                    while (!s.CueDue)
                        f.FeedChunk(s);
                    Ctx.Must(s.MarkCue(), "MarkCue");
                    var lines = s.View.PromptLines;
                    x.Check(lines.Count == 3 && lines[1] == Prompt.PauseCue,
                        $"the split prompt shows its two segments with a pause cue between: {string.Join(" / ", lines)}");
                    f.FeedNoise(s, 1);
                    x.Check(s.PressDone(), "the split prompt's Done is accepted one sample after the cue: no gap is enforced");
                    while (s.Stage != Stage.Review)
                        f.FeedChunk(s);
                    Ctx.Must(s.Keep(), "Keep");
                    splitDone = true;
                }
                else
                {
                    Takes.Short(s, f);
                    Ctx.Must(s.Keep(), "Keep");
                }
            }
            x.Check(silenceDone && splitDone, "the session reached the silence and the split prompts");
            Ctx.Must(s.End(), "End");
        }

        // A11: enrollment refuses a dead mic, passes on speech, and a floor-level take is flagged.
        static void Liveness(Ctx x)
        {
            RecorderSession s = x.Start(x.CasesRoot, new SessionSetup("S05", Condition.Quiet, Phase.Pilot, 1));
            var silent = new Feeder(0, addNoise: false);
            s.SetTapArmed(true);
            silent.FeedNoise(s, 3 * 48000);
            x.Check(s.Stage == Stage.Enrolling && s.View.LiveFrames == 0 && !s.BeginTake(),
                $"3 s of all-zero input from an armed tap: still enrolling, no take can begin (level {s.View.LevelDb} dBFS)");
            s.SetTapArmed(false);
            silent.Feed(s, x.Speech("cease_fire"));
            x.Check(s.Stage == Stage.Enrolling && s.View.LiveFrames == 0,
                "fixture speech with the tap not armed: still enrolling");
            s.SetTapArmed(true);
            silent.Feed(s, x.Speech("cease_fire"), () => s.Stage != Stage.Enrolling);
            x.Check(s.Stage == Stage.Ready && s.View.LiveFrames >= R5Recorder.Liveness.FramesNeeded,
                $"fixture speech with the tap armed: enrollment passes ({s.View.LiveFrames} live frames)");

            string dead = s.View.PromptId;
            Takes.Record(s, silent, new float[4800]);
            SessionView review = s.View;
            Ctx.Must(s.Keep(), "Keep");
            string live = s.View.PromptId;
            Takes.Record(s, new Feeder(505), x.Speech(live));
            bool liveFlag = s.View.AtFloor;
            Ctx.Must(s.Keep(), "Keep");
            var w = new Written(s.Folder);
            x.Check(review.AtFloor && review.LoudestDb < Levels.FloorDb && (bool)w.Take(dead, 1)["atFloor"],
                $"an all-zero take: the review warns with its level ({review.LoudestDb} dBFS) and the record holds atFloor true");
            x.Check(!liveFlag && !(bool)w.Take(live, 1)["atFloor"], "a speech take: atFloor false");
            Ctx.Must(s.End(), "End");

            RecorderSession again = x.Start(x.CasesRoot, new SessionSetup("S05", Condition.Quiet, Phase.Pilot, 2));
            again.SetTapArmed(true);
            float[] speech = x.Speech("cease_fire");
            int firstLive = Enumerable.Range(0, speech.Length).First(i => Math.Abs(speech[i]) > 0.01f);
            silent.Feed(again, speech.Skip(firstLive).Take(5 * Levels.FrameSamples).ToArray());
            int partial = again.View.LiveFrames;
            Ctx.Must(again.Interrupt(), "Interrupt during enrollment");
            x.Check(partial > 0 && again.View.LiveFrames == 0 && again.Stage == Stage.Enrolling,
                $"a pause during enrollment drops the {partial} live frames counted, so liveness is proven again");
            Ctx.Must(again.End(), "End");
        }

        // A12: the three conditions.
        static void Conditions(Ctx x)
        {
            string Shape(Condition c, string clip, double volume, int startAt)
            {
                RecorderSession s = x.Start(x.CasesRoot, new SessionSetup("S06", c, Phase.Pilot, 1, clip, volume));
                var f = new Feeder(606 + (int)c);
                Takes.Enroll(x, s, f);
                Ctx.Must(s.BeginTake(), "BeginTake");
                if (c == Condition.GameAudio)
                {
                    f.FeedNoise(s, startAt);
                    Ctx.Must(s.MarkGameAudioStart(), "MarkGameAudioStart");
                }
                while (!s.CueDue)
                    f.FeedChunk(s);
                Ctx.Must(s.MarkCue(), "MarkCue");
                f.FeedNoise(s, 4800);
                Ctx.Must(s.PressDone(), "PressDone");
                while (s.Stage != Stage.Review)
                    f.FeedChunk(s);
                Ctx.Must(s.Keep(), "Keep");
                Ctx.Must(s.End(), "End");
                var w = new Written(s.Folder);
                string line = w.RecordLines[0];
                int at = line.IndexOf("\"gameAudio\": ", StringComparison.Ordinal);
                string shape = line.Substring(at, line.IndexOf(", \"atFloor\"", StringComparison.Ordinal) - at);
                Console.WriteLine($"  {s.SessionId}: header condition {w.Header["condition"]}; {shape}");
                return shape;
            }

            x.Check(Shape(Condition.Quiet, null, 0, 0) == "\"gameAudio\": null", "quiet: gameAudio is null");
            x.Check(Shape(Condition.PostExertion, null, 0, 0) == "\"gameAudio\": null",
                "post-exertion: a label only, gameAudio is null");

            bool noClip = RecorderSession.TryStart(x.CasesRoot,
                new SessionSetup("S06", Condition.GameAudio, Phase.Pilot, 1, null, 0.6), x.Device, x.Prompts, x.Grammar,
                Ctx.Started, out _, out string refusal);
            x.Check(!noClip && !Directory.Exists(Path.Combine(x.CasesRoot, "S06-game-audio-1")),
                $"a game-audio session with no clip does not start: {refusal}");
            bool loud = RecorderSession.TryStart(x.CasesRoot,
                new SessionSetup("S06", Condition.GameAudio, Phase.Pilot, 1, "title-loop", 1.5), x.Device, x.Prompts,
                x.Grammar, Ctx.Started, out _, out string loudRefusal);
            x.Check(!loud, $"a game-audio volume above 1 does not start: {loudRefusal}");

            x.Check(Shape(Condition.GameAudio, "title-loop", 0.6, 1234)
                    == "\"gameAudio\": {\"clip\": \"title-loop\", \"start\": 1234, \"volume\": 0.6}",
                "game-audio: the record holds the clip id, its playback start sample and the volume");
        }
    }
}
