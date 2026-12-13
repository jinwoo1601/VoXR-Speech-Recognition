// ============================================================================
// Purpose:  One take's captured samples and its cue and done positions: a lead of
//           at least 0.5 s before the cue, the done press (or the silence
//           prompt's fixed window), and exactly 1.0 s of tail after it
// Layer:    R5Recorder.Core
// Owns:     TakeCapture (class)
// Depends:  Prompt
// ============================================================================
using System;

namespace R5Recorder
{
    public sealed class TakeCapture
    {
        public const int SampleRate = 48000;
        public const int LeadSamples = SampleRate / 2;
        public const int TailSamples = SampleRate;

        readonly int _silenceSamples;
        float[] _samples = new float[SampleRate * 8];

        public TakeCapture(Prompt prompt)
        {
            _silenceSamples = prompt.Kind == PromptKind.Silence
                ? (int)Math.Round(prompt.SilenceSeconds * SampleRate)
                : 0;
        }

        // The take is the first Count samples.
        public float[] Samples => _samples;
        public int Count { get; private set; }

        // -1 until set.
        public int Cue { get; private set; } = -1;
        public int Done { get; private set; } = -1;

        public bool CueDue => Cue < 0 && Count >= LeadSamples;
        public bool Complete => Done >= 0 && Count == Done + TailSamples;

        // Appends samples, never past the end of the tail; returns how many it took.
        public int Append(float[] samples, int count)
        {
            int room = Done >= 0 ? Done + TailSamples - Count : int.MaxValue;
            int n = Math.Min(count, room);
            if (n <= 0)
                return 0;
            if (Count + n > _samples.Length)
                Array.Resize(ref _samples, Math.Max(_samples.Length * 2, Count + n));
            Array.Copy(samples, 0, _samples, Count, n);
            Count += n;
            return n;
        }

        // The cue shows now: at the samples captured so far. The silence prompt's
        // window, and so its done index, is fixed from here.
        public bool MarkCue()
        {
            if (!CueDue)
                return false;
            Cue = Count;
            if (_silenceSamples > 0)
                Done = Cue + _silenceSamples;
            return true;
        }

        public bool PressDone()
        {
            if (_silenceSamples > 0 || Cue < 0 || Done >= 0 || Count <= Cue)
                return false;
            Done = Count;
            return true;
        }
    }
}
