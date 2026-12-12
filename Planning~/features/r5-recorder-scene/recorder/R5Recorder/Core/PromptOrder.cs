// ============================================================================
// Purpose:  The seeded per-speaker prompt order: the seed derived from the speaker
//           id and a Fisher-Yates shuffle driven by it
// Layer:    R5Recorder.Core
// Owns:     PromptOrder (static class)
// Depends:  Prompt, Digest
// ============================================================================
using System.Collections.Generic;

namespace R5Recorder
{
    // Self-contained arithmetic, never System.Random, so the desktop driver and an
    // IL2CPP device build give one speaker the same order.
    public static class PromptOrder
    {
        // FNV-1a 32 over the UTF-8 of "r5-order:" + speaker, kept non-negative.
        public static int SeedFor(string speaker)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (byte b in Digest.Utf8.GetBytes("r5-order:" + speaker))
                {
                    hash ^= b;
                    hash *= 16777619;
                }
                return (int)(hash & 0x7FFFFFFF);
            }
        }

        public static IReadOnlyList<Prompt> Shuffle(IReadOnlyList<Prompt> prompts, int seed)
        {
            var order = new Prompt[prompts.Count];
            for (int i = 0; i < order.Length; i++)
                order[i] = prompts[i];
            ulong state = (ulong)seed;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = (int)(SplitMix64(ref state) % (ulong)(i + 1));
                Prompt swap = order[i];
                order[i] = order[j];
                order[j] = swap;
            }
            return order;
        }

        static ulong SplitMix64(ref ulong state)
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
