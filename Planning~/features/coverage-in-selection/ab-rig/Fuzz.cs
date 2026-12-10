// ============================================================================
// Purpose:  The rig's --fuzz verb: seeded random grammars over the sound-alike pair words and random utterances over them, parsed switch on and switch off (cross-command-sound-alike A8, A9, A11, A18)
// Layer:    Planning.AbRig
// Owns:     Fuzz (internal static class)
// Depends:  Program, VoxrCommandParser, VoxrSlotDefinition, VoxrCommandDefinition, VoxrSoundAlikeOptions, VoxrNumberParser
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
    // Staged only when the parser has the exact extraction (stage.sh greps for it), so a stage of
    // a revision without it still builds.
    static class Fuzz
    {
        const float Gate = 0.6f;
        const float MinConfidence = 0.4f;
        const int UtterancesPerGrammar = 200;

        static readonly string[][] Homophones =
        {
            new[] { "to", "two", "too" },
            new[] { "for", "four", "fore" },
            new[] { "one", "won" },
            new[] { "eight", "ate" },
        };

        static readonly string[] PairWords = { "to", "two", "too", "for", "four", "fore", "one", "won", "eight", "ate" };

        static readonly string[] OrdinaryWords =
        {
            "set", "heading", "go", "base", "now", "fire", "target", "close", "range", "track",
            "mark", "switch", "weapons", "stop", "full", "ahead", "wait", "dial", "call", "hold",
        };

        static readonly string[] Digits =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        };

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register()
        {
            Program.FuzzHook = Run;
        }
#pragma warning restore CA2255

        sealed class Figures
        {
            internal long Utterances;
            internal long Grammars;
            internal long Patterns;
            internal long PatternsLedByASlot;
            internal long PatternsLedByAnOptional;
            internal long Triggered;
            internal long InvariantViolations;
            internal long InvariantViolationsParseLevel;
            internal long TriggerSkips;
            internal long WholeExtractionMismatches;
            internal long LeanCountDisagreements;
            internal long Fallbacks;
            internal long FallbacksDroppingARescue;
            internal long GatedCountLowerSwitchOn;
            internal long EagerPrefixes;
            internal long EagerCommits;
            internal long EagerCommitsPairTaken;
            internal long EagerCommitsFromExact;
            internal long EagerViolations;
            internal long EagerPairCommitsFollowedByADroppingFallback;
            internal int Shown;
        }

        sealed class World
        {
            internal VoxrSlotDefinition[] Slots;
            internal VoxrCommandDefinition[] Commands;
            internal VoxrCommandParser On;
            internal VoxrCommandParser Off;
            internal HashSet<string> GrammarWords;
            internal string[] GrammarWordList;
        }

        static int Run(string[] args)
        {
            if (!TryInt(args, "--fuzz", out int count) || count < 1)
            {
                Console.Error.WriteLine("usage: --fuzz <n> --seed <s> [--write <file>]");
                return 2;
            }
            if (!TryInt(args, "--seed", out int seed))
            {
                Console.Error.WriteLine("--fuzz needs --seed <s>");
                return 2;
            }
            int writeAt = Array.IndexOf(args, "--write");
            string writePath = writeAt >= 0 && writeAt + 1 < args.Length ? args[writeAt + 1] : null;
            if (writeAt >= 0 && writePath == null)
            {
                Console.Error.WriteLine("--write needs a file");
                return 2;
            }

            var rng = new Random(seed);
            var f = new Figures();
            var written = writePath != null ? new List<string>(count) : null;
            World world = null;

            for (int u = 0; u < count; u++)
            {
                if (u % UtterancesPerGrammar == 0)
                {
                    world = NewWorld(rng);
                    f.Grammars++;
                    foreach (var command in world.Commands)
                    {
                        foreach (var pattern in command.Patterns)
                        {
                            f.Patterns++;
                            if (pattern[0].StartsWith("{", StringComparison.Ordinal))
                                f.PatternsLedByASlot++;
                            if (pattern[0].StartsWith("?", StringComparison.Ordinal) || pattern[0].StartsWith("{?", StringComparison.Ordinal))
                                f.PatternsLedByAnOptional++;
                        }
                    }
                }

                string utterance = NewUtterance(rng, world);
                written?.Add(utterance);
                Check(world, utterance, f);
                f.Utterances++;
            }

            if (writePath != null)
                File.WriteAllLines(writePath, written);

            Print("utterances", f.Utterances);
            Print("grammars", f.Grammars);
            Print("patterns", f.Patterns);
            Print("patterns_led_by_a_slot", f.PatternsLedByASlot);
            Print("patterns_led_by_an_optional", f.PatternsLedByAnOptional);
            Print("triggered", f.Triggered);
            Print("invariant_violations", f.InvariantViolations);
            Print("invariant_violations_parse_level", f.InvariantViolationsParseLevel);
            Print("trigger_skips", f.TriggerSkips);
            Print("whole_extraction_mismatches", f.WholeExtractionMismatches);
            Print("lean_count_disagreements", f.LeanCountDisagreements);
            Print("fallbacks", f.Fallbacks);
            Print("fallbacks_dropping_a_rescue", f.FallbacksDroppingARescue);
            Print("gated_count_lower_switch_on", f.GatedCountLowerSwitchOn);
            Print("eager_prefixes", f.EagerPrefixes);
            Print("eager_commits", f.EagerCommits);
            Print("eager_commits_pair_taken", f.EagerCommitsPairTaken);
            Print("eager_commits_from_exact", f.EagerCommitsFromExact);
            Print("eager_violations", f.EagerViolations);
            Print("eager_pair_commits_followed_by_a_dropping_fallback", f.EagerPairCommitsFollowedByADroppingFallback);

            bool green =
                f.InvariantViolations == 0
                && f.TriggerSkips == 0
                && f.WholeExtractionMismatches == 0
                && f.LeanCountDisagreements == 0
                && f.EagerViolations == 0;
            Console.Out.WriteLine("result=" + (green ? "green" : "red"));
            return green ? 0 : 1;
        }

        static void Print(string key, long value) =>
            Console.Out.WriteLine(key + "=" + value.ToString(CultureInfo.InvariantCulture));

        static bool TryInt(string[] args, string flag, out int value)
        {
            value = 0;
            int at = Array.IndexOf(args, flag);
            return at >= 0
                && at + 1 < args.Length
                && int.TryParse(args[at + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        // ---- The checks ----

        static void Check(World w, string text, Figures f)
        {
            string[] tokens = text.Split(' ');

            CheckLeanCount(w.On, tokens, text, f, "on");
            var throughPairs = Copy(w.On, w.On.ExtractInternal(tokens, text, null));
            CheckLeanCount(w.Off, tokens, text, f, "off");

            var on = w.On.Parse(text);
            var fallback = w.On.LastSoundAlikeFallback;
            var off = w.Off.Parse(text);
            bool triggered = w.On.ExactExtractionTriggers(tokens);
            if (triggered)
                f.Triggered++;

            if (!triggered && !SameCommands(throughPairs, off))
            {
                f.TriggerSkips++;
                Show(f, "trigger skip", text, throughPairs, off);
            }

            if (fallback != null)
            {
                f.Fallbacks++;
                foreach (var entry in fallback)
                {
                    if (entry.CountExact == 0)
                    {
                        f.FallbacksDroppingARescue++;
                        break;
                    }
                }
                if (!SameCommands(on, off))
                {
                    f.WholeExtractionMismatches++;
                    Show(f, "whole-extraction mismatch", text, on, off);
                }
            }

            var gatedOn = CountByIntent(on, Gate);
            var gatedOff = CountByIntent(off, Gate);
            bool violated = false;
            bool lower = false;
            foreach (var kv in gatedOff)
            {
                gatedOn.TryGetValue(kv.Key, out int n);
                if (n != kv.Value)
                    violated = true;
                if (n < kv.Value)
                    lower = true;
            }
            if (violated)
            {
                f.InvariantViolations++;
                Show(f, "invariant violation", text, on, off);
            }
            if (lower)
                f.GatedCountLowerSwitchOn++;

            var allOn = CountByIntent(on, float.MinValue);
            foreach (var kv in CountByIntent(off, float.MinValue))
            {
                allOn.TryGetValue(kv.Key, out int n);
                if (n != kv.Value)
                {
                    f.InvariantViolationsParseLevel++;
                    break;
                }
            }

            CheckEager(w, tokens, fallback, f);
        }

        // The lean count must give the full extraction's tally, and the tally must be the full
        // extraction's own commands at or above the gate.
        static void CheckLeanCount(VoxrCommandParser parser, string[] tokens, string text, Figures f, string side)
        {
            parser.CountExtraction(tokens);
            var lean = (int[])parser.IntentTally.Clone();
            int n = parser.ExtractInternal(tokens, text, null);
            var full = parser.IntentTally;
            var counted = CountByIntent(Copy(parser, n), Gate);

            bool agree = true;
            var names = parser.TallyIntents;
            for (int id = 0; id < names.Length; id++)
            {
                counted.TryGetValue(names[id], out int c);
                if (lean[id] != full[id] || full[id] != c)
                    agree = false;
            }
            if (!agree)
            {
                f.LeanCountDisagreements++;
                if (f.Shown++ < 10)
                    Console.Error.WriteLine($"lean count disagreement ({side}): {text}");
            }
        }

        static void CheckEager(World w, string[] tokens, VoxrSoundAlikeFallbackIntent[] fallback, Figures f)
        {
            for (int n = 1; n <= tokens.Length; n++)
            {
                var prefix = new string[n];
                Array.Copy(tokens, prefix, n);
                string text = string.Join(" ", prefix);
                f.EagerPrefixes++;

                var verdict = w.On.TryEagerCommit(prefix, null, Gate, MinConfidence);
                if (verdict != EagerCommitVerdict.Commit)
                    continue;

                var winner = w.On.LastEagerWinner;
                f.EagerCommits++;
                if (winner.FromExact)
                    f.EagerCommitsFromExact++;
                string intent = w.Commands[winner.CommandIndex].Intent;

                if (winner.Substitutions > 0)
                {
                    f.EagerCommitsPairTaken++;
                    if (fallback != null)
                    {
                        foreach (var entry in fallback)
                        {
                            if (entry.Intent == intent && entry.CountExact < entry.CountThroughPairs)
                            {
                                f.EagerPairCommitsFollowedByADroppingFallback++;
                                break;
                            }
                        }
                    }
                }

                // The switch-off parser is the exact side by construction.
                var namer = winner.FromExact ? w.Off : w.On;
                var named = Copy(namer, namer.ExtractInternal(prefix, text, null));
                string why = null;
                if (named.Length == 0 || named[0].Command.Intent != intent || named[0].Command.MatchedPatternIndex != winner.PatternIndex)
                    why = "the winner is not its own extraction's first command";

                var rising = new float[n];
                var falling = new float[n];
                for (int i = 0; i < n; i++)
                {
                    rising[i] = 0.5f + i / 1000f;
                    falling[i] = 0.95f - i / 1000f;
                }
                var firstRising = Copy(w.On, w.On.ParseInternal(prefix, text, rising));
                var firstFalling = Copy(w.On, w.On.ParseInternal(prefix, text, falling));

                if (why == null && firstRising.Length == 0)
                    why = "the flush fires nothing";
                if (why == null)
                {
                    var fired = firstRising[0].Command;
                    int start = Array.IndexOf(rising, fired.Confidence);
                    int end = Array.IndexOf(falling, firstFalling[0].Command.Confidence) + 1;
                    int winnerStart = winner.StartIdx;
                    while (winnerStart < winner.EndIdx && prefix[winnerStart] == VoxrCommandParser.UnkToken)
                        winnerStart++;
                    int winnerEnd = winner.EndIdx;
                    while (winnerEnd > winnerStart && prefix[winnerEnd - 1] == VoxrCommandParser.UnkToken)
                        winnerEnd--;

                    if (fired.Intent != intent || fired.MatchedPatternIndex != winner.PatternIndex)
                        why = $"the flush fires {fired.Intent}#{fired.MatchedPatternIndex} first";
                    else if (SlotText(fired) != SlotText(named[0].Command))
                        why = $"the flush fires slots {SlotText(fired)}, the winner's are {SlotText(named[0].Command)}";
                    else if (start != winnerStart || end != winnerEnd)
                        why = $"the flush fires span [{start},{end}), the winner's is [{winnerStart},{winnerEnd})";
                }

                if (why != null)
                {
                    f.EagerViolations++;
                    if (f.Shown++ < 10)
                        Console.Error.WriteLine($"eager violation: {text} -> {intent}#{winner.PatternIndex}: {why}");
                }
            }
        }

        static void Show(Figures f, string what, string text, VoxrCommandResult[] on, VoxrCommandResult[] off)
        {
            if (f.Shown++ >= 10)
                return;
            Console.Error.WriteLine($"{what}: {text}");
            Console.Error.WriteLine("  on:  " + Describe(on));
            Console.Error.WriteLine("  off: " + Describe(off));
        }

        static string Describe(VoxrCommandResult[] results)
        {
            var parts = new List<string>();
            foreach (var r in results)
                parts.Add($"{r.Command.Intent}#{r.Command.MatchedPatternIndex}:{r.Command.Score.ToString("F4", CultureInfo.InvariantCulture)}:{SlotText(r.Command)}");
            return string.Join(" | ", parts);
        }

        static VoxrCommandResult[] Copy(VoxrCommandParser parser, int count)
        {
            var copy = new VoxrCommandResult[count];
            Array.Copy(parser.ResultBuffer, copy, count);
            return copy;
        }

        static string SlotText(VoxrCommand cmd)
        {
            var parts = new string[cmd.Slots.Length];
            for (int s = 0; s < parts.Length; s++)
                parts[s] = cmd.Slots[s].Name + "=" + cmd.Slots[s].Value;
            return string.Join(",", parts);
        }

        static bool SameCommands(VoxrCommandResult[] a, VoxrCommandResult[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                var x = a[i].Command;
                var y = b[i].Command;
                if (
                    x.Intent != y.Intent
                    || x.MatchedPatternIndex != y.MatchedPatternIndex
                    || x.Score != y.Score
                    || x.Confidence != y.Confidence
                    || SlotText(x) != SlotText(y)
                )
                    return false;
            }
            return true;
        }

        static Dictionary<string, int> CountByIntent(VoxrCommandResult[] results, float gate)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in results)
            {
                if (r.Command.Score < gate)
                    continue;
                counts.TryGetValue(r.Command.Intent, out int n);
                counts[r.Command.Intent] = n + 1;
            }
            return counts;
        }

        // ---- Grammars ----

        static World NewWorld(Random rng)
        {
            var slots = new List<VoxrSlotDefinition>();
            int slotCount = rng.Next(1, 4);
            for (int s = 0; s < slotCount; s++)
            {
                string name = "s" + s;
                if (rng.NextDouble() < 0.65)
                {
                    int min = rng.Next(1, 4);
                    int max = min + rng.Next(0, 3);
                    slots.Add(VoxrSlotDefinition.NumberSequence(name, min, max));
                }
                else
                {
                    int values = rng.Next(2, 5);
                    var set = new HashSet<string>(StringComparer.Ordinal);
                    while (set.Count < values)
                        set.Add(rng.NextDouble() < 0.4 ? Word(rng) + " " + Word(rng) : Word(rng));
                    var list = new string[set.Count];
                    set.CopyTo(list);
                    slots.Add(new VoxrSlotDefinition(name, list));
                }
            }

            var commands = new List<VoxrCommandDefinition>();
            int commandCount = rng.Next(3, 7);
            for (int c = 0; c < commandCount; c++)
            {
                var patterns = new string[rng.Next(1, 3)][];
                for (int p = 0; p < patterns.Length; p++)
                    patterns[p] = NewPattern(rng, slots);
                // Now and then two definitions share an intent.
                string intent = c > 0 && rng.NextDouble() < 0.1 ? "c" + rng.Next(0, c) : "c" + c;
                commands.Add(new VoxrCommandDefinition(intent, patterns));
            }

            var world = new World { Slots = slots.ToArray(), Commands = commands.ToArray() };
            world.On = new VoxrCommandParser(
                world.Slots,
                world.Commands,
                VoxrCommandParser.DefaultCoverageWeight,
                Program.FollowUpWords()
            );
            world.Off = new VoxrCommandParser(
                world.Slots,
                world.Commands,
                VoxrCommandParser.DefaultCoverageWeight,
                Program.FollowUpWords(),
                soundAlikes: VoxrSoundAlikeOptions.Off
            );

            world.GrammarWords = new HashSet<string>(StringComparer.Ordinal);
            string json = VoxrCommandParser.GenerateGrammarJson(world.Slots, world.Commands, Program.FollowUpWords());
            foreach (var phrase in JsonSerializer.Deserialize<string[]>(json))
            {
                foreach (string word in phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (word != VoxrCommandParser.UnkToken)
                        world.GrammarWords.Add(word);
                }
            }
            world.GrammarWordList = new string[world.GrammarWords.Count];
            world.GrammarWords.CopyTo(world.GrammarWordList);
            Array.Sort(world.GrammarWordList, StringComparer.Ordinal);
            return world;
        }

        static string Word(Random rng) =>
            rng.NextDouble() < 0.4 ? PairWords[rng.Next(PairWords.Length)] : OrdinaryWords[rng.Next(OrdinaryWords.Length)];

        static string[] NewPattern(Random rng, List<VoxrSlotDefinition> slots)
        {
            var elements = new List<string>();
            var used = new HashSet<int>();
            bool anyRequired = false;
            int length = rng.Next(1, 5);
            for (int e = 0; e < length; e++)
            {
                double roll = rng.NextDouble();
                if (roll < 0.35 && used.Count < slots.Count)
                {
                    int s;
                    do
                        s = rng.Next(slots.Count);
                    while (used.Contains(s));
                    used.Add(s);
                    bool optional = rng.NextDouble() < 0.15;
                    elements.Add(optional ? "{?s" + s + "}" : "{s" + s + "}");
                    anyRequired |= !optional;
                }
                else if (roll < 0.5)
                {
                    elements.Add("?" + Word(rng));
                }
                else
                {
                    elements.Add(Word(rng));
                    anyRequired = true;
                }
            }
            // A pattern of optionals alone is outside what this verb measures.
            if (!anyRequired)
                elements.Add(Word(rng));
            return elements.ToArray();
        }

        // ---- Utterances ----

        static string NewUtterance(Random rng, World w)
        {
            var words = new List<string>();
            if (rng.NextDouble() < 0.15)
            {
                var fragment = Render(rng, w);
                words.AddRange(fragment.GetRange(0, rng.Next(1, fragment.Count + 1)));
            }

            int commands = rng.Next(1, 4);
            for (int c = 0; c < commands; c++)
            {
                var rendered = Render(rng, w);
                if (rng.NextDouble() < 0.1)
                {
                    var first = new List<string>(rendered);
                    Swap(rng, first, 0.5);
                    words.AddRange(first);
                }
                words.AddRange(rendered);
            }

            Swap(rng, words, 0.2);

            var heard = new List<string>();
            foreach (string word in words)
            {
                double roll = rng.NextDouble();
                if (roll < 0.05)
                    continue;
                heard.Add(word);
                if (roll < 0.07)
                    heard.Add(word);
                else if (roll < 0.12)
                    heard.Add(w.GrammarWordList[rng.Next(w.GrammarWordList.Length)]);
                else if (roll < 0.14)
                    heard.Add(VoxrCommandParser.UnkToken);
            }
            if (heard.Count == 0)
                heard.Add(words.Count > 0 ? words[0] : w.GrammarWordList[0]);

            // The decoder returns only grammar words.
            for (int i = 0; i < heard.Count; i++)
            {
                if (!w.GrammarWords.Contains(heard[i]))
                    heard[i] = VoxrCommandParser.UnkToken;
            }
            return string.Join(" ", heard);
        }

        static List<string> Render(Random rng, World w)
        {
            var command = w.Commands[rng.Next(w.Commands.Length)];
            var pattern = command.Patterns[rng.Next(command.Patterns.Length)];
            var words = new List<string>();
            foreach (string element in pattern)
            {
                if (element.StartsWith("{", StringComparison.Ordinal))
                {
                    bool optional = element.StartsWith("{?", StringComparison.Ordinal);
                    if (optional && rng.NextDouble() < 0.5)
                        continue;
                    string name = element.Substring(optional ? 2 : 1, element.Length - (optional ? 3 : 2));
                    var slot = Array.Find(w.Slots, s => s.Name == name);
                    if (slot.Type == VoxrSlotType.NumberSequence)
                    {
                        int n = rng.Next(Math.Max(1, slot.MinWords - 1), slot.MaxWords + 2);
                        for (int d = 0; d < n; d++)
                            words.Add(Digits[rng.Next(Digits.Length)]);
                    }
                    else
                    {
                        words.AddRange(slot.Values[rng.Next(slot.Values.Length)].Split(' '));
                    }
                }
                else if (element.StartsWith("?", StringComparison.Ordinal))
                {
                    if (rng.NextDouble() < 0.5)
                        words.Add(element.Substring(1));
                }
                else
                {
                    words.Add(element);
                }
            }
            return words;
        }

        static void Swap(Random rng, List<string> words, double chance)
        {
            for (int i = 0; i < words.Count; i++)
            {
                if (rng.NextDouble() >= chance)
                    continue;
                foreach (var group in Homophones)
                {
                    if (Array.IndexOf(group, words[i]) >= 0)
                    {
                        words[i] = group[rng.Next(group.Length)];
                        break;
                    }
                }
            }
        }
    }
}
