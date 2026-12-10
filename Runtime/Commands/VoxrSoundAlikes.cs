// ============================================================================
// Purpose:  Sound-alike matching: the declared pair, the declarations a parser is built with, and the live-pair table
// Layer:    Runtime.Commands
// Owns:     VoxrSoundAlikePair (public serializable struct), VoxrSoundAlikeOptions, VoxrSoundAlikeTable (internal sealed classes)
// Depends:  VoxrNumberParser, VoxrCommandParser (UnkToken)
// ============================================================================
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VoXR.Commands
{
    /// <summary>
    /// A directed sound-alike pair: a <see cref="Written"/> word, as a pattern writes it or as a
    /// number slot reads a digit, that the decoder may return as the <see cref="Heard"/> word.
    /// </summary>
    /// <remarks>
    /// One direction only: <c>("four", "full")</c> lets a heard "full" stand for a written
    /// "four", and says nothing about a written "full". A pair is live only while both words are
    /// in the active grammar, because the decoder can only return grammar words.
    /// </remarks>
    [Serializable]
    public struct VoxrSoundAlikePair : IEquatable<VoxrSoundAlikePair>
    {
        [Tooltip("The word as a pattern writes it, or the digit a number slot reads. Lowercase, one word.")]
        [SerializeField]
        string written;

        [Tooltip("The word the decoder may return in its place. Lowercase, one word.")]
        [SerializeField]
        string heard;

        public VoxrSoundAlikePair(string written, string heard)
        {
            this.written = written;
            this.heard = heard;
        }

        public string Written => written;

        public string Heard => heard;

        public bool Equals(VoxrSoundAlikePair other) =>
            string.Equals(written, other.written, StringComparison.Ordinal)
            && string.Equals(heard, other.heard, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is VoxrSoundAlikePair other && Equals(other);

        public override int GetHashCode() =>
            ((written?.GetHashCode() ?? 0) * 397) ^ (heard?.GetHashCode() ?? 0);

        public override string ToString() => written + "→" + heard;
    }

    // What a parser is built with: the switch and the consumer's two lists, as declared. Nothing
    // here is validated or filtered; VoxrSoundAlikeTable.Build does both against the grammar.
    internal sealed class VoxrSoundAlikeOptions
    {
        internal static readonly VoxrSoundAlikeOptions Default = new VoxrSoundAlikeOptions(true, null, null);

        internal static readonly VoxrSoundAlikeOptions Off = new VoxrSoundAlikeOptions(false, null, null);

        internal readonly bool Enabled;
        internal readonly VoxrSoundAlikePair[] PairsAdded;
        internal readonly VoxrSoundAlikePair[] BuiltInPairsSwitchedOff;

        internal VoxrSoundAlikeOptions(
            bool enabled,
            VoxrSoundAlikePair[] pairsAdded,
            VoxrSoundAlikePair[] builtInPairsSwitchedOff
        )
        {
            Enabled = enabled;
            PairsAdded = pairsAdded ?? Array.Empty<VoxrSoundAlikePair>();
            BuiltInPairsSwitchedOff = builtInPairsSwitchedOff ?? Array.Empty<VoxrSoundAlikePair>();
        }
    }

    // The live pairs of one parser, fixed at its construction. The matcher asks them two
    // questions, Matches and DigitFor; the pattern-against-pattern checks below are built from
    // the same pairs. Switched off, or with no pair live in the grammar, the table is empty and
    // every question reduces to exact matching: that is what makes "off" today's matcher.
    internal sealed class VoxrSoundAlikeTable
    {
        // True homophones only, each entered both ways (adr-0010). Table order is the stable
        // order every lookup below resolves ties in.
        internal static readonly VoxrSoundAlikePair[] BuiltInPairs =
        {
            new VoxrSoundAlikePair("two", "to"),
            new VoxrSoundAlikePair("to", "two"),
            new VoxrSoundAlikePair("two", "too"),
            new VoxrSoundAlikePair("too", "two"),
            new VoxrSoundAlikePair("to", "too"),
            new VoxrSoundAlikePair("too", "to"),
            new VoxrSoundAlikePair("four", "for"),
            new VoxrSoundAlikePair("for", "four"),
            new VoxrSoundAlikePair("four", "fore"),
            new VoxrSoundAlikePair("fore", "four"),
            new VoxrSoundAlikePair("for", "fore"),
            new VoxrSoundAlikePair("fore", "for"),
            new VoxrSoundAlikePair("one", "won"),
            new VoxrSoundAlikePair("won", "one"),
            new VoxrSoundAlikePair("eight", "ate"),
            new VoxrSoundAlikePair("ate", "eight"),
        };

        internal static readonly VoxrSoundAlikeTable Off =
            new VoxrSoundAlikeTable(false, Array.Empty<VoxrSoundAlikePair>());

        readonly VoxrSoundAlikePair[] _livePairs;
        readonly Dictionary<string, string[]> _heardByWritten;
        readonly Dictionary<string, string> _digitByHeard;
        readonly HashSet<string> _heardWords;

        VoxrSoundAlikeTable(bool isOn, VoxrSoundAlikePair[] livePairs)
        {
            IsOn = isOn;
            HasPairs = livePairs.Length > 0;
            _livePairs = livePairs;
            _heardByWritten = new Dictionary<string, string[]>(StringComparer.Ordinal);
            _digitByHeard = new Dictionary<string, string>(StringComparer.Ordinal);
            _heardWords = new HashSet<string>(StringComparer.Ordinal);

            var heards = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var pair in livePairs)
            {
                _heardWords.Add(pair.Heard);

                if (!heards.TryGetValue(pair.Written, out var list))
                {
                    list = new List<string>();
                    heards[pair.Written] = list;
                }
                list.Add(pair.Heard);

                // A heard word that is itself a digit word already reads as that digit, so only
                // a non-digit gets a digit to stand for. The first live pair in table order wins
                // when two digits could claim the same heard word.
                if (
                    VoxrNumberParser.DigitVocabulary.Contains(pair.Written)
                    && !VoxrNumberParser.DigitVocabulary.Contains(pair.Heard)
                    && !_digitByHeard.ContainsKey(pair.Heard)
                )
                    _digitByHeard[pair.Heard] = pair.Written;
            }

            foreach (var entry in heards)
                _heardByWritten[entry.Key] = entry.Value.ToArray();
        }

        internal bool IsOn { get; }

        // Whether any pair is live. A field so the matcher's per-literal compare can test it before
        // calling Matches, and a table with nothing live costs exact matching one branch.
        internal readonly bool HasPairs;

        internal IReadOnlyList<VoxrSoundAlikePair> LivePairs => _livePairs;

        // Builds the live set of a switched-on table for one grammar: the built-in pairs minus
        // those switched off, plus those added, keeping a pair only when both its words are
        // grammar words. A bad declaration is reported and left out, never thrown. A switched-off
        // parser takes Off instead and never collects the grammar's words.
        internal static VoxrSoundAlikeTable Build(
            VoxrSoundAlikeOptions options,
            HashSet<string> grammarWords
        )
        {
            options = options ?? VoxrSoundAlikeOptions.Default;

            var switchedOff = new HashSet<VoxrSoundAlikePair>();
            for (int i = 0; i < options.BuiltInPairsSwitchedOff.Length; i++)
            {
                var pair = options.BuiltInPairsSwitchedOff[i];
                string problem =
                    DeclarationProblem(pair)
                    ?? (Array.IndexOf(BuiltInPairs, pair) < 0 ? "it is not a built-in pair" : null);
                if (problem != null)
                {
                    WarnIgnored("built-in pair switched off", i, pair, problem);
                    continue;
                }
                switchedOff.Add(pair);
            }

            var declared = new List<VoxrSoundAlikePair>(BuiltInPairs.Length + options.PairsAdded.Length);
            foreach (var pair in BuiltInPairs)
            {
                if (!switchedOff.Contains(pair))
                    declared.Add(pair);
            }

            for (int i = 0; i < options.PairsAdded.Length; i++)
            {
                var pair = options.PairsAdded[i];
                string problem = DeclarationProblem(pair);
                if (problem != null)
                {
                    WarnIgnored("pair added", i, pair, problem);
                    continue;
                }
                if (!declared.Contains(pair))
                    declared.Add(pair);
            }

            var live = new List<VoxrSoundAlikePair>(declared.Count);
            foreach (var pair in declared)
            {
                if (IsGrammarWord(pair.Written, grammarWords) && IsGrammarWord(pair.Heard, grammarWords))
                    live.Add(pair);
            }

            return new VoxrSoundAlikeTable(true, live.ToArray());
        }

        // Whether a written word matches a heard one: the same word, or a live pair from the
        // first to the second. The one word-equivalence the parser's structural checks share.
        internal bool Matches(string written, string heard)
        {
            if (string.Equals(written, heard, StringComparison.Ordinal))
                return true;

            if (!HasPairs || !_heardByWritten.TryGetValue(written, out var heards))
                return false;

            for (int i = 0; i < heards.Length; i++)
            {
                if (string.Equals(heards[i], heard, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        // Whether a word is the heard word of some live pair: the only words Matches, DigitFor
        // and the start words a parser widens with HeardFor treat differently from exact matching.
        internal bool IsHeard(string word) => _heardWords.Count != 0 && _heardWords.Contains(word);

        // The digit word a heard non-digit stands for inside a number slot, or null.
        internal string DigitFor(string heard) =>
            _digitByHeard.Count != 0 && _digitByHeard.TryGetValue(heard, out string digit)
                ? digit
                : null;

        // The words a written word may be heard as besides itself, in table order.
        internal string[] HeardFor(string written) =>
            _heardByWritten.Count != 0 && _heardByWritten.TryGetValue(written, out var heards)
                ? heards
                : Array.Empty<string>();

        // Whether two written words could be matched by one heard word. Pattern-against-pattern
        // checks ask this, since what they compare is two words the speaker might be heard
        // saying at the same position.
        internal bool CouldBeHeardAlike(string a, string b)
        {
            if (Matches(a, b) || Matches(b, a))
                return true;

            foreach (string heard in HeardFor(a))
            {
                if (Matches(b, heard))
                    return true;
            }

            return false;
        }

        // Whether a number slot could start on the word heard for this written word: a digit, or
        // a heard word that stands for one.
        internal bool CouldBeHeardAsDigit(string written)
        {
            if (VoxrNumberParser.DigitVocabulary.Contains(written) || DigitFor(written) != null)
                return true;

            foreach (string heard in HeardFor(written))
            {
                if (VoxrNumberParser.DigitVocabulary.Contains(heard) || DigitFor(heard) != null)
                    return true;
            }

            return false;
        }

        // One line for the debug window and the construction-time report.
        internal string Describe()
        {
            if (!IsOn)
                return "off";
            if (_livePairs.Length == 0)
                return "on, no pair live in the active grammar";

            var sb = new StringBuilder();
            for (int i = 0; i < _livePairs.Length; i++)
            {
                if (i > 0)
                    sb.Append(", ");
                sb.Append(_livePairs[i].ToString());
            }
            return sb.ToString();
        }

        // The decoder's unknown-word marker is a grammar entry but no word anyone says.
        static bool IsGrammarWord(string word, HashSet<string> grammarWords) =>
            word != VoxrCommandParser.UnkToken && grammarWords.Contains(word);

        static string DeclarationProblem(VoxrSoundAlikePair pair) =>
            WordProblem(pair.Written)
            ?? WordProblem(pair.Heard)
            ?? (string.Equals(pair.Written, pair.Heard, StringComparison.Ordinal)
                ? "both words are the same"
                : null);

        static string WordProblem(string word)
        {
            if (string.IsNullOrWhiteSpace(word))
                return "a word is empty";

            foreach (char c in word)
            {
                if (char.IsWhiteSpace(c))
                    return $"\"{word}\" holds a space; a pair is one word heard as one word";
            }

            if (word != word.ToLowerInvariant())
                return $"\"{word}\" has uppercase letters; the decoder returns lowercase, so it would never match";

            return null;
        }

        static void WarnIgnored(string list, int index, VoxrSoundAlikePair pair, string problem)
        {
            Debug.LogWarning(
                $"[VoxrCommandParser] Sound-alike {list} [{index}] (\"{pair.Written}\" heard as "
                    + $"\"{pair.Heard}\") is ignored: {problem}."
            );
        }
    }
}
