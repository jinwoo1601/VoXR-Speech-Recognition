// ============================================================================
// Purpose:  Encodes a take's float samples as the store's take file: a 48 kHz
//           mono 16-bit PCM WAV, counting the samples it clamps
// Layer:    R5Recorder.Core
// Owns:     TakeEncoder (static class)
// Depends:  TakeCapture (SampleRate)
// ============================================================================
using System;

namespace R5Recorder
{
    public static class TakeEncoder
    {
        const int HeaderBytes = 44;

        // Each sample is clamped to ±1.0 and counted when clamped (NaN counts and
        // writes 0), then written as round(x * 32767), half to even as Python's round.
        public static byte[] Encode(float[] samples, int count, out int clipped)
        {
            var wav = new byte[HeaderBytes + 2 * count];
            WriteHeader(wav, count);
            clipped = 0;
            for (int i = 0; i < count; i++)
            {
                double x = samples[i];
                if (double.IsNaN(x))
                {
                    x = 0;
                    clipped++;
                }
                else if (x > 1)
                {
                    x = 1;
                    clipped++;
                }
                else if (x < -1)
                {
                    x = -1;
                    clipped++;
                }
                short v = (short)Math.Round(x * 32767, MidpointRounding.ToEven);
                wav[HeaderBytes + 2 * i] = (byte)v;
                wav[HeaderBytes + 2 * i + 1] = (byte)(v >> 8);
            }
            return wav;
        }

        static void WriteHeader(byte[] wav, int count)
        {
            int dataBytes = 2 * count;
            Ascii(wav, 0, "RIFF");
            Int32(wav, 4, 36 + dataBytes);
            Ascii(wav, 8, "WAVE");
            Ascii(wav, 12, "fmt ");
            Int32(wav, 16, 16);
            Int16(wav, 20, 1);
            Int16(wav, 22, 1);
            Int32(wav, 24, TakeCapture.SampleRate);
            Int32(wav, 28, TakeCapture.SampleRate * 2);
            Int16(wav, 32, 2);
            Int16(wav, 34, 16);
            Ascii(wav, 36, "data");
            Int32(wav, 40, dataBytes);
        }

        static void Ascii(byte[] b, int at, string s)
        {
            for (int i = 0; i < s.Length; i++)
                b[at + i] = (byte)s[i];
        }

        static void Int16(byte[] b, int at, int v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
        }

        static void Int32(byte[] b, int at, int v)
        {
            for (int i = 0; i < 4; i++)
                b[at + i] = (byte)(v >> (8 * i));
        }
    }
}
