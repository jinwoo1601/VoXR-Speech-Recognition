// ============================================================================
// Purpose:  Enrollment's liveness gate: no take starts until the tap is armed and
//           the input level has been above the liveness threshold for 100 ms
// Layer:    R5Recorder.Core
// Owns:     Liveness (class)
// Depends:  Levels
// ============================================================================
namespace R5Recorder
{
    public sealed class Liveness
    {
        public const int FramesNeeded = 10;

        readonly Levels _levels = new Levels();

        public int LiveFrames { get; private set; }
        public bool Passed => LiveFrames >= FramesNeeded;
        public double LevelDb => _levels.LastDb;

        public void Feed(float[] samples, int count, bool tapArmed)
        {
            int above = _levels.Add(samples, count, Levels.LiveDb);
            if (tapArmed)
                LiveFrames += above;
        }

        public void Reset() => LiveFrames = 0;
    }
}
