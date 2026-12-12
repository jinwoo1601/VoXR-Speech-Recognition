// ============================================================================
// Purpose:  What the panel may show of a session. Every field comes from the
//           prompt list, the session's counts or the input level; none can carry
//           anything the recogniser produced
// Layer:    R5Recorder.Core
// Owns:     Stage (enum), SessionView (class)
// Depends:  PromptKind
// ============================================================================
using System.Collections.Generic;

namespace R5Recorder
{
    public enum Stage
    {
        Enrolling,
        Ready,
        Lead,
        Speaking,
        Tail,
        Review,
        Finished,
    }

    public sealed class SessionView
    {
        public Stage Stage { get; internal set; }
        public string Session { get; internal set; }

        // The prompt presented now; null once the session has none left.
        public string PromptId { get; internal set; }
        public PromptKind PromptKind { get; internal set; }
        public IReadOnlyList<string> PromptLines { get; internal set; }

        public int PromptNumber { get; internal set; }
        public int PromptCount { get; internal set; }
        public int TakeNumber { get; internal set; }

        // The last 10 ms frame's level, dBFS.
        public double LevelDb { get; internal set; }

        // Enrollment: frames counted towards liveness, of Liveness.FramesNeeded.
        public int LiveFrames { get; internal set; }

        public bool CueDue { get; internal set; }

        // The take under review, or in progress.
        public bool TapOverflow { get; internal set; }
        public bool RingOverflow { get; internal set; }
        public bool AtFloor { get; internal set; }
        public double LoudestDb { get; internal set; }

        public int TakesWritten { get; internal set; }
    }
}
