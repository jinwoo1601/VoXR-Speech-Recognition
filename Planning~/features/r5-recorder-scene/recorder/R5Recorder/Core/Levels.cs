// ============================================================================
// Purpose:  The input level in 10 ms frames (480 samples), RMS in dBFS, with the
//           recorder's provisional floor and liveness thresholds
// Layer:    R5Recorder.Core
// Owns:     Levels (class)
// Depends:  (none)
// ============================================================================
using System;

namespace R5Recorder
{
    public sealed class Levels
    {
        public const int FrameSamples = 480;

        // Provisional thresholds. Below FloorDb is a dead or silent mic (AAudio
        // delivers zeros on Quest 3); above LiveDb counts towards liveness. A quiet
        // room on Quest 3 peaks near -83 dBFS pre-DSP (A15, 2026-12-13), so the floor
        // sits below that.
        public const double FloorDb = -100;
        public const double LiveDb = -60;

        // The level of an all-zero frame.
        public const double SilentDb = -120;

        double _sumSquares;
        int _filled;

        public double LastDb { get; private set; } = SilentDb;
        public double LoudestDb { get; private set; } = SilentDb;

        // Adds samples; returns how many frames completed here were above aboveDb.
        public int Add(float[] samples, int count, double aboveDb)
        {
            int above = 0;
            for (int i = 0; i < count; i++)
            {
                float x = samples[i];
                if (!float.IsNaN(x))
                    _sumSquares += (double)x * x;
                if (++_filled < FrameSamples)
                    continue;
                double db = 10 * Math.Log10(Math.Max(_sumSquares / FrameSamples, 1e-12));
                LastDb = db;
                if (db > LoudestDb)
                    LoudestDb = db;
                if (db > aboveDb)
                    above++;
                _sumSquares = 0;
                _filled = 0;
            }
            return above;
        }
    }
}
