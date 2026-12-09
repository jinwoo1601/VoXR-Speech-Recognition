// ============================================================================
// Purpose:  Feeds test cases through VoxrCommandParser with threshold filtering, produces results matrix
// Layer:    Runtime.Testing
// Owns:     VoxrBatchTestRunner (public class)
// Depends:  VoxrCommandParser, VoxrSlotDefinition, VoxrCommandDefinition, VoxrCommandSet, VoxrTestCase, VoxrTestResult, VoxrSpeechRecogniser, IRegisteredSlotNames, RegisteredSlotNames
// ============================================================================
using System;
using System.Collections.Generic;
using System.Text;
using VoXR.Commands;

namespace VoXR.Testing
{
    public class VoxrBatchTestRunner
    {
        readonly VoxrCommandParser _parser;
        readonly Dictionary<string, VoxrCommandDefinition> _defsByIntent;
        readonly float _minScore;
        readonly float _minConfidence;
        readonly IRegisteredSlotNames _registeredSlots;

        public VoxrBatchTestRunner(VoxrSlotDefinition[] slots, VoxrCommandDefinition[] commands,
            float minScore = 0.6f, float minConfidence = 0.4f,
            float coverageWeight = VoxrCommandParser.DefaultCoverageWeight,
            string[] registeredSlotNames = null
        )
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            _registeredSlots = ToRegisteredSlots(registeredSlotNames);

            // The caller's threshold goes to the parser as well as to the gate below (issue
            // #140): the parser's construction-time sibling scan predicts what a gate will do
            // with this grammar, and the gate it should predict is this harness's own. Named,
            // because the parameters between it and coverageWeight keep their defaults.
            _parser = new VoxrCommandParser(
                slots,
                commands,
                coverageWeight,
                minScore: minScore,
                registeredSlots: _registeredSlots
            );
            _defsByIntent = IndexByIntent(commands);
            _minScore = minScore;
            _minConfidence = minConfidence;
        }

        public VoxrBatchTestRunner(VoxrSlotDefinition[] slots, VoxrCommandSet[] sets,
            string[] activeSetNames, float minScore = 0.6f, float minConfidence = 0.4f,
            float coverageWeight = VoxrCommandParser.DefaultCoverageWeight,
            string[] registeredSlotNames = null
        )
        {
            if (slots == null) throw new ArgumentNullException(nameof(slots));
            if (sets == null) throw new ArgumentNullException(nameof(sets));
            if (activeSetNames == null) throw new ArgumentNullException(nameof(activeSetNames));
            _registeredSlots = ToRegisteredSlots(registeredSlotNames);

            var setLookup = new Dictionary<string, VoxrCommandSet>(sets.Length, StringComparer.Ordinal);
            foreach (var set in sets)
                setLookup[set.Name] = set;

            int total = 0;
            foreach (var name in activeSetNames)
            {
                if (!setLookup.ContainsKey(name))
                    throw new ArgumentException($"Unknown command set name: '{name}'.", nameof(activeSetNames));
                total += setLookup[name].Commands.Length;
            }

            var commands = new VoxrCommandDefinition[total];
            int offset = 0;
            foreach (var name in activeSetNames)
            {
                var c = setLookup[name].Commands;
                Array.Copy(c, 0, commands, offset, c.Length);
                offset += c.Length;
            }

            _parser = new VoxrCommandParser(
                slots,
                commands,
                coverageWeight,
                minScore: minScore,
                registeredSlots: _registeredSlots
            );
            _defsByIntent = IndexByIntent(commands);
            _minScore = minScore;
            _minConfidence = minConfidence;
        }

        // The game's registered slot names as the parser's fixed source (F7). Null or empty is no
        // source — today's runner. A null name is refused, as RegisterSlotResolver(null, …) is,
        // because RegisteredSlotNames would accept one.
        static IRegisteredSlotNames ToRegisteredSlots(string[] registeredSlotNames)
        {
            if (registeredSlotNames == null || registeredSlotNames.Length == 0)
                return null;
            foreach (var name in registeredSlotNames)
                if (name == null)
                    throw new ArgumentNullException(nameof(registeredSlotNames));
            return new RegisteredSlotNames(registeredSlotNames);
        }

        // Mirrors CommandSetManager.BuildLookup — ordinal, last definition wins on a repeated
        // intent — so the harness resolves an intent to the same definition the recogniser does.
        static Dictionary<string, VoxrCommandDefinition> IndexByIntent(
            VoxrCommandDefinition[] commands
        )
        {
            var byIntent = new Dictionary<string, VoxrCommandDefinition>(
                commands.Length,
                StringComparer.Ordinal
            );
            for (int i = 0; i < commands.Length; i++)
                byIntent[commands[i].Intent] = commands[i];
            return byIntent;
        }

        public VoxrBatchResults RunAll(VoxrTestCase[] testCases)
        {
            if (testCases == null) throw new ArgumentNullException(nameof(testCases));

            var results = new VoxrTestResult[testCases.Length];
            for (int i = 0; i < testCases.Length; i++)
                results[i] = Run(testCases[i]);

            return new VoxrBatchResults(results);
        }

        public VoxrTestResult Run(VoxrTestCase testCase)
        {
            if (testCase == null) throw new ArgumentNullException(nameof(testCase));

            VoxrWord[] words = null;
            if (testCase.wordConfidence >= 0f)
                words = VoxrSpeechRecogniser.CreateSimulatedWords(
                    testCase.input, testCase.wordConfidence);

            var parseResults = words != null
                ? _parser.Parse(testCase.input, words)
                : _parser.Parse(testCase.input);

            string acceptedIntent = null;
            VoxrSlotMatch[] acceptedSlots = null;
            float bestScore = 0f;
            float bestConfidence = -1f;
            string rejectReason = null;

            if (parseResults.Length == 0)
            {
                if (testCase.ExpectsRejection)
                    return MakeResult(testCase, null, null, 0f, -1f, true, null,
                        parseResults, words);

                return MakeResult(testCase, null, null, 0f, -1f, false,
                    $"expected intent '{testCase.expectedIntent}' but no pattern matched",
                    parseResults, words);
            }

            for (int i = 0; i < parseResults.Length; i++)
            {
                var cmd = parseResults[i].Command;

                if (!PassesThresholds(cmd, out string reason))
                {
                    if (cmd.Score > bestScore)
                    {
                        bestScore = cmd.Score;
                        bestConfidence = cmd.Confidence;
                        rejectReason = reason;
                    }
                    continue;
                }

                acceptedIntent = cmd.Intent;
                acceptedSlots = cmd.Slots;
                bestScore = cmd.Score;
                bestConfidence = cmd.Confidence;
                rejectReason = null;
                break;
            }

            // Compare against expectations
            bool passed;
            string failureReason;

            if (testCase.ExpectsRejection)
            {
                if (acceptedIntent == null)
                {
                    passed = true;
                    failureReason = null;
                }
                else
                {
                    passed = false;
                    failureReason = $"expected rejection but got intent '{acceptedIntent}'";
                }
            }
            else if (acceptedIntent == null)
            {
                passed = false;
                failureReason = rejectReason != null
                    ? $"expected intent '{testCase.expectedIntent}' but rejected: {rejectReason}"
                    : $"expected intent '{testCase.expectedIntent}' but no command accepted";
            }
            else if (!string.Equals(acceptedIntent, testCase.expectedIntent, StringComparison.Ordinal))
            {
                passed = false;
                failureReason = $"expected intent '{testCase.expectedIntent}' but got '{acceptedIntent}'";
            }
            else
            {
                string slotFailure = CheckSlots(testCase.expectedSlots, acceptedSlots);
                passed = slotFailure == null;
                failureReason = slotFailure;
            }

            return MakeResult(testCase, acceptedIntent, acceptedSlots, bestScore, bestConfidence,
                passed, failureReason, parseResults, words);
        }

        bool PassesThresholds(VoxrCommand cmd, out string rejectReason)
        {
            if (cmd.Score < _minScore)
            {
                rejectReason = FormattableString.Invariant(
                    $"score {cmd.Score:F2} < minScore {_minScore:F2}");
                return false;
            }
            // Completeness (issue #73), kept in step with the recogniser's own gate and for the
            // same reason it is independent of score there. Without it this harness would report
            // PASS for an utterance the runtime refuses — certifying a grammar against behaviour
            // the user will never see, on exactly the case the runtime fix exists to catch.
            //
            // A registered slot resolver lets the runtime fill a required slot the speaker
            // omitted, from game state (#148). Given the game's registered slot names (F7), this
            // harness scores as the runtime does — its parser reads the same snapshot and applies
            // the same arithmetic — and where every unfilled required slot is a registered one it
            // reports "would ask resolver for '…'", the point at which the runtime would consult
            // a resolver. It never calls one: a resolver is game code, a corpus run has no game
            // running, and whether the game fills the slot or declines it cannot be known here.
            // So that verdict is a rejection, and the cut is one-way: a case expecting rejection
            // passes on it, and a passing row carries no CSV reason, though the runtime may fire
            // the command if the game fills.
            //
            // That verdict is given only where the registered slots are the utterance's only gap:
            // a candidate the runtime would skip on confidence before asking any resolver (Step
            // 3b) reports its confidence instead.
            //
            // With no names it rules on the utterance alone, as before, and "required slot
            // unfilled" may name a slot the game resolves. Read a FAIL carrying that reason as
            // "incomplete as spoken", not as "will not fire", and check whether the game resolves
            // that slot before changing the grammar.
            if (
                _defsByIntent.TryGetValue(cmd.Intent, out var def)
                && VoxrCommandParser.HasUnfilledRequiredSlot(cmd, def)
            )
            {
                rejectReason = "required slot unfilled";
                if (_registeredSlots != null)
                {
                    // Pattern order; the walk yields a repeated slot twice, so name each once.
                    var names = new List<string>();
                    bool allRegistered = true;
                    foreach (
                        string slotName in new VoxrCommandParser.UnfilledRequiredSlots(cmd, def)
                    )
                    {
                        if (!_registeredSlots.Contains(slotName))
                        {
                            allRegistered = false;
                            break;
                        }
                        if (!names.Contains(slotName))
                            names.Add(slotName);
                    }
                    if (allRegistered)
                        rejectReason =
                            cmd.Confidence >= 0f && cmd.Confidence < _minConfidence
                                ? ConfidenceReason(cmd)
                                : "would ask resolver for '" + string.Join("', '", names) + "'";
                }
                return false;
            }
            if (cmd.Confidence >= 0f && cmd.Confidence < _minConfidence)
            {
                rejectReason = ConfidenceReason(cmd);
                return false;
            }
            rejectReason = null;
            return true;
        }

        string ConfidenceReason(VoxrCommand cmd)
        {
            return FormattableString.Invariant(
                $"confidence {cmd.Confidence:F2} < minConfidence {_minConfidence:F2}"
            );
        }

        static string CheckSlots(ExpectedSlot[] expected, VoxrSlotMatch[] actual)
        {
            if (expected == null || expected.Length == 0)
                return null;

            foreach (var exp in expected)
            {
                bool found = false;
                for (int i = 0; i < actual.Length; i++)
                {
                    if (string.Equals(actual[i].Name, exp.name, StringComparison.Ordinal))
                    {
                        found = true;
                        if (!string.Equals(actual[i].Value, exp.value, StringComparison.Ordinal))
                        {
                            return $"slot '{exp.name}': expected '{exp.value}' but got '{actual[i].Value}'";
                        }
                        break;
                    }
                }

                if (!found)
                    return $"expected slot '{exp.name}' not found in result";
            }

            return null;
        }

        VoxrTestResult MakeResult(VoxrTestCase testCase, string actualIntent,
            VoxrSlotMatch[] actualSlots, float score, float confidence,
            bool passed, string failureReason,
            VoxrCommandResult[] parseResults, VoxrWord[] words)
        {
#if UNITY_EDITOR
            // Build per-command diagnostic attempts from parser diagnostics
            //
            // Reads only LastParseDiagnostics, deliberately: LastBarredRounds (issue #144) is
            // published for the session log, whose unit is one utterance, while this harness
            // reports one row per TEST CASE against an expected intent — a round that produced
            // no command has no place in that shape. A barred round is therefore invisible
            // here, the same as it was before #144.
            var parseDiag = _parser.LastParseDiagnostics;
            VoxrMatchAttempt[] attempts;

            if (parseResults.Length > 0 && parseDiag != null && parseDiag.Length > 0)
            {
                int count = Math.Min(parseResults.Length, parseDiag.Length);
                attempts = new VoxrMatchAttempt[count];
                for (int i = 0; i < count; i++)
                {
                    var cmd = parseResults[i].Command;
                    bool accepted = PassesThresholds(cmd, out string reason);

                    attempts[i] = new VoxrMatchAttempt(
                        cmd.Intent, parseDiag[i].PatternString,
                        cmd.Score, _minScore, cmd.Confidence, _minConfidence,
                        null,
                        reason,
                        accepted,
                        parseDiag[i].DescribeTiedRival(),
                        parseDiag[i].TiedRivalIsSibling,
                        barred: false,
                        runnerUpIntent: parseDiag[i].RunnerUpIntent,
                        runnerUpScore: parseDiag[i].RunnerUpScore,
                        substitutions: parseDiag[i].Substitutions
                    );
                }
            }
            else
            {
                attempts = new[] { new VoxrMatchAttempt(
                    actualIntent, null, score, _minScore,
                    confidence, _minConfidence, null,
                    failureReason ?? "no match", actualIntent != null) };
            }

            var diagWords = words ?? Array.Empty<VoxrWord>();
            var diagnostics = new VoxrMatchDiagnostics(testCase.input, diagWords, attempts, 0);

            return new VoxrTestResult(testCase, actualIntent, actualSlots,
                score, confidence, passed, failureReason, diagnostics);
#else
            return new VoxrTestResult(testCase, actualIntent, actualSlots,
                score, confidence, passed, failureReason);
#endif
        }

        public static string ToCsv(VoxrBatchResults results)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Input,Expected,Actual,Score,Confidence,Status,Reason");

            foreach (var r in results.Results)
            {
                string expected = r.TestCase.ExpectsRejection ? "(none)" : r.TestCase.expectedIntent;
                string actual = r.ActualIntent ?? "(none)";
                string status = r.Passed ? "PASS" : "FAIL";
                string reason = r.FailureReason != null ? CsvEscape(r.FailureReason) : "";

                sb.AppendLine($"{CsvEscape(r.TestCase.input)},{CsvEscape(expected)}," +
                    $"{CsvEscape(actual)},{r.Score:F2},{r.Confidence:F2},{status},{reason}");
            }

            return sb.ToString();
        }

        static string CsvEscape(string value)
        {
            if (value == null) return "";
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }
    }
}
