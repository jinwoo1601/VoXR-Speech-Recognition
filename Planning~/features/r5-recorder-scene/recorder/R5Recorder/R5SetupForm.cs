// ============================================================================
// Purpose:  The setup panel's fields (speaker id, condition, phase, session
//           number, game-audio volume), changed with the stick, and the session
//           setup they make
// Layer:    Assets.R5Recorder (host copy; not part of the package)
// Owns:     R5SetupForm (class), SetupField (enum)
// Depends:  SessionSetup, Condition, Phase
// ============================================================================
using System;
using System.Collections.Generic;

namespace R5Recorder
{
    enum SetupField
    {
        Speaker,
        Condition,
        Phase,
        Number,
        Volume,
    }

    sealed class R5SetupForm
    {
        static readonly SetupField[] WithVolume =
            { SetupField.Speaker, SetupField.Condition, SetupField.Phase, SetupField.Number, SetupField.Volume };

        static readonly SetupField[] WithoutVolume =
            { SetupField.Speaker, SetupField.Condition, SetupField.Phase, SetupField.Number };

        int _cursor;

        public int SpeakerNumber { get; private set; } = 1;
        public Condition Condition { get; private set; } = Condition.Quiet;
        public Phase Phase { get; private set; } = Phase.Pilot;
        public int Number { get; private set; } = 1;

        // The next number free on the headset; the operator may raise Number above it.
        public int Proposed { get; private set; } = 1;

        public int VolumeTenths { get; private set; } = 5;

        public IReadOnlyList<SetupField> Fields => Condition == Condition.GameAudio ? WithVolume : WithoutVolume;
        public SetupField Selected => Fields[Math.Min(_cursor, Fields.Count - 1)];
        public string Speaker => "S" + SpeakerNumber.ToString("00");

        // Returns whether the speaker or condition changed, so the number needs proposing.
        public bool Change(int step)
        {
            switch (Selected)
            {
                case SetupField.Speaker:
                    SpeakerNumber = Wrap(SpeakerNumber - 1 + step, 99) + 1;
                    return true;
                case SetupField.Condition:
                    Condition = (Condition)Wrap((int)Condition + step, 3);
                    _cursor = Math.Min(_cursor, Fields.Count - 1);
                    return true;
                case SetupField.Phase:
                    Phase = (Phase)Wrap((int)Phase + step, 2);
                    return false;
                case SetupField.Number:
                    Number = Math.Max(Proposed, Number + step);
                    return false;
                default:
                    VolumeTenths = Math.Max(0, Math.Min(10, VolumeTenths + step));
                    return false;
            }
        }

        public void Move(int step) => _cursor = Math.Max(0, Math.Min(Fields.Count - 1, _cursor + step));

        public void Propose(int next)
        {
            Proposed = next;
            Number = next;
        }

        public SessionSetup ToSetup(string gameAudioClip) =>
            new SessionSetup(Speaker, Condition, Phase, Number, gameAudioClip, VolumeTenths / 10.0);

        static int Wrap(int value, int count) => ((value % count) + count) % count;
    }
}
