// ============================================================================
// Purpose:  What the operator sets before a session (speaker, condition, phase,
//           session number, game audio) and what the device reports for the
//           header, with the store's spellings of each value
// Layer:    R5Recorder.Core
// Owns:     Condition, Phase (enums), StoreNames (static class), SessionSetup,
//           DeviceFacts (classes)
// Depends:  (none)
// ============================================================================
using System.Collections.Generic;

namespace R5Recorder
{
    public enum Condition
    {
        Quiet,
        GameAudio,
        PostExertion,
    }

    public enum Phase
    {
        Pilot,
        Campaign,
    }

    // The values exactly as R5-STORE.md spells them.
    public static class StoreNames
    {
        public const string Interrupted = "interrupted";

        public static readonly IReadOnlyList<string> RedoReasons =
            new[] { "misread", "cough-or-noise", "spoke-before-cue", Interrupted };

        public static string Of(Condition condition)
        {
            switch (condition)
            {
                case Condition.GameAudio: return "game-audio";
                case Condition.PostExertion: return "post-exertion";
                default: return "quiet";
            }
        }

        public static string Of(Phase phase) => phase == Phase.Campaign ? "campaign" : "pilot";
    }

    public sealed class SessionSetup
    {
        public readonly string Speaker;
        public readonly Condition Condition;
        public readonly Phase Phase;
        public readonly int Number;

        // The game-audio clip's id, or null when the build supplied none.
        public readonly string GameAudioClip;

        // 0 to 1.
        public readonly double GameAudioVolume;

        public SessionSetup(string speaker, Condition condition, Phase phase, int number, string gameAudioClip = null,
            double gameAudioVolume = 0)
        {
            Speaker = speaker;
            Condition = condition;
            Phase = phase;
            Number = number;
            GameAudioClip = gameAudioClip;
            GameAudioVolume = gameAudioVolume;
        }

        public string SessionId => $"{Speaker}-{StoreNames.Of(Condition)}-{Number}";
    }

    public sealed class DeviceFacts
    {
        public readonly string Device;
        public readonly string Os;
        public readonly string Package;
        public readonly string Libvosk;

        public DeviceFacts(string device, string os, string package, string libvosk)
        {
            Device = device;
            Os = os;
            Package = package;
            Libvosk = libvosk;
        }
    }
}
