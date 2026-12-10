// ============================================================================
// Purpose:  Editor-only diagnostic structs capturing per-utterance match attempts
// Layer:    Runtime.Commands (UNITY_EDITOR only)
// Owns:     VoxrMatchDiagnostics, VoxrMatchAttempt, VoxrDiagnosticSubstitution, VoxrDiagnosticSlotMatch (internal readonly structs)
// Depends:  VoxrWord, VoxrSoundAlikeFallbackIntent
// ============================================================================
#if UNITY_EDITOR
using System;

namespace VoXR.Commands
{
    internal readonly struct VoxrMatchDiagnostics
    {
        public readonly string InputText;

        public readonly VoxrWord[] Words;

        public readonly VoxrMatchAttempt[] Attempts;

        public readonly int Frame;

        /// <summary>
        /// Each intent whose count of commands at or above minScore differed between the
        /// extraction through sound-alike pairs and the exact extraction, when the parse kept the
        /// exact one; empty when it kept the extraction through pairs. <see cref="Attempts"/> are
        /// the kept extraction's.
        /// </summary>
        public readonly VoxrSoundAlikeFallbackIntent[] SoundAlikeFallback;

        public VoxrMatchDiagnostics(string inputText, VoxrWord[] words,
            VoxrMatchAttempt[] attempts, int frame,
            VoxrSoundAlikeFallbackIntent[] soundAlikeFallback = null)
        {
            InputText = inputText;
            Words = words ?? Array.Empty<VoxrWord>();
            Attempts = attempts ?? Array.Empty<VoxrMatchAttempt>();
            Frame = frame;
            SoundAlikeFallback = soundAlikeFallback ?? Array.Empty<VoxrSoundAlikeFallbackIntent>();
        }
    }

    internal readonly struct VoxrMatchAttempt
    {
        public readonly string Intent;

        public readonly string Pattern;

        public readonly float Score;

        public readonly float MinScore;

        public readonly float AggregateConfidence;

        public readonly float MinConfidence;

        public readonly VoxrDiagnosticSlotMatch[] Slots;

        public readonly string RejectReason;

        public readonly bool IsAccepted;

        /// <summary>
        /// The equally-good rival this attempt beat on registration order alone, as
        /// <c>intent (pattern N)</c>, or null when nothing tied it. Optional because most
        /// attempts are not built from a parse round at all — a confirm/cancel resolution or a
        /// pending timeout has no candidate set behind it.
        /// </summary>
        public readonly string TiedRival;

        /// <summary>
        /// Whether <see cref="TiedRival"/> was a sibling rival — one dropped word apart from the
        /// winner, which is speech ambiguity the runtime can offer as a choice — rather than a
        /// grammar-authoring hazard such as two duplicate patterns under different intents.
        /// Meaningless when <see cref="TiedRival"/> is null.
        /// </summary>
        public readonly bool TiedRivalIsSibling;

        /// <summary>
        /// Whether this attempt records a round the leading-required-miss bar refused: the
        /// candidate won selection and consumed its span, but produced no command. Always
        /// accompanied by <see cref="IsAccepted"/> false and a <see cref="RejectReason"/> of
        /// <c>barred</c>. Distinguishable from an ordinary rejection because the bar refuses
        /// before a result exists, so <see cref="Slots"/> is always empty here.
        /// </summary>
        public readonly bool Barred;

        /// <summary>
        /// The intent of the round's second-ranked candidate — what would have won had the
        /// winner not been there — or null when the round had only one candidate. Ranked by the
        /// same order selection used, so "second" means second by every key and not merely by
        /// score. Distinct from <see cref="TiedRival"/>, which is set only on an exact tie: a
        /// runner-up is recorded however far behind it finished. May equal
        /// <see cref="Intent"/> — a command's own second phrasing, or the same pattern at a
        /// later start index. Null on the synthetic attempts that come from no parse round.
        /// </summary>
        public readonly string RunnerUpIntent;

        /// <summary>
        /// That candidate's score, or -1 when there was no runner-up. Because earliest start
        /// outranks score in selection, this can exceed <see cref="Score"/>.
        /// </summary>
        public readonly float RunnerUpScore;

        /// <summary>
        /// Each heard word this attempt's match took through a live sound-alike pair, in word
        /// order. Empty for an exact match and for the synthetic attempts that come from no parse
        /// round.
        /// </summary>
        public readonly VoxrDiagnosticSubstitution[] Substitutions;

        public VoxrMatchAttempt(string intent, string pattern, float score, float minScore,
            float aggregateConfidence, float minConfidence, VoxrDiagnosticSlotMatch[] slots,
            string rejectReason,
            bool isAccepted,
            string tiedRival = null,
            bool tiedRivalIsSibling = false,
            bool barred = false,
            string runnerUpIntent = null,
            float runnerUpScore = -1f,
            VoxrDiagnosticSubstitution[] substitutions = null
        )
        {
            Intent = intent;
            Pattern = pattern;
            Score = score;
            MinScore = minScore;
            AggregateConfidence = aggregateConfidence;
            MinConfidence = minConfidence;
            Slots = slots ?? Array.Empty<VoxrDiagnosticSlotMatch>();
            RejectReason = rejectReason;
            IsAccepted = isAccepted;
            TiedRival = tiedRival;
            TiedRivalIsSibling = tiedRivalIsSibling;
            Barred = barred;
            RunnerUpIntent = runnerUpIntent;
            RunnerUpScore = runnerUpScore;
            Substitutions = substitutions ?? Array.Empty<VoxrDiagnosticSubstitution>();
        }
    }

    /// <summary>
    /// One heard word a match took as a different written word through a live sound-alike
    /// pair: <see cref="Heard"/> at word <see cref="Position"/> of the whitespace-split input,
    /// matched as <see cref="Written"/>, a pattern literal or the digit a number slot read.
    /// </summary>
    internal readonly struct VoxrDiagnosticSubstitution
    {
        public readonly string Heard;

        public readonly string Written;

        public readonly int Position;

        public VoxrDiagnosticSubstitution(string heard, string written, int position)
        {
            Heard = heard;
            Written = written;
            Position = position;
        }
    }

    internal readonly struct VoxrDiagnosticSlotMatch
    {
        public readonly string Name;

        public readonly string Value;

        public readonly int StartWord;

        public readonly int EndWord;

        public readonly float Confidence;

        /// <summary>
        /// The reason a registered resolver gave for filling this slot from game state ("main
        /// target"), or null when the speaker said it. Its presence <em>is</em> the distinction —
        /// the same shape <see cref="VoxrMatchAttempt.Barred"/> took. A resolver-filled slot was
        /// never spoken, so it has no word span: <see cref="StartWord"/>, <see cref="EndWord"/>
        /// and <see cref="Confidence"/> are all -1 on one.
        /// </summary>
        public readonly string ResolutionReason;

        // Optional and trailing, like VoxrMatchAttempt's `barred`: every existing construction
        // site describes a spoken slot and stays unedited.
        public VoxrDiagnosticSlotMatch(string name, string value,
            int startWord, int endWord, float confidence,
            string resolutionReason = null)
        {
            Name = name;
            Value = value;
            StartWord = startWord;
            EndWord = endWord;
            Confidence = confidence;
            ResolutionReason = resolutionReason;
        }
    }
}
#endif
