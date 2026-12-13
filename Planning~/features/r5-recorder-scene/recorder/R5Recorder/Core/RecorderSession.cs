// ============================================================================
// Purpose:  One recording session as a state machine: enrollment, then per
//           prompt a take (lead, speaking, tail) and the operator's Keep or Redo,
//           which writes the take; the Unity scene and the desktop driver both
//           feed it samples and presses and read its View
// Layer:    R5Recorder.Core
// Owns:     RecorderSession (class)
// Depends:  SessionSetup, DeviceFacts, PromptList, PinnedGrammar, PromptOrder,
//           PromptQueue, TakeCapture, TakeEncoder, Levels, Liveness,
//           SessionWriter, SessionView, JsonWriter
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace R5Recorder
{
    // Every input returns whether it was accepted; one that does not fit the
    // session's state is refused and changes nothing. Recogniser finals enter only
    // through AddFinal and leave only in a take's record: the View has no field
    // that can carry them.
    public sealed class RecorderSession
    {
        public const string RecorderVersion = "r5-recorder 1";

        const string CaptureJson =
            "{\"sampleRate\": 48000, \"channels\": 1, \"format\": \"pcm16\", \"leadSeconds\": 0.5, \"tailSeconds\": 1.0}";

        enum State
        {
            Enrolling,
            Ready,
            Taking,
            Review,
            Finished,
        }

        sealed class Take
        {
            public readonly Prompt Prompt;
            public readonly int Number;
            public readonly TakeCapture Capture;
            public readonly Levels Levels = new Levels();
            public readonly List<string> Finals = new List<string>();
            public bool TapOverflow;
            public bool RingOverflow;
            public int GameAudioStart;
            // The sample count at which the take was cut short, by a leave or by the
            // tap's overflow; null while it runs to the end of its tail.
            public int? Cut;

            public Take(Prompt prompt, int number)
            {
                Prompt = prompt;
                Number = number;
                Capture = new TakeCapture(prompt);
            }

            public bool Overflowed => TapOverflow || RingOverflow;
            public bool AtFloor => Levels.LoudestDb < Levels.FloorDb;
        }

        readonly SessionSetup _setup;
        readonly SessionWriter _writer;
        readonly PromptQueue _queue;
        readonly Dictionary<string, int> _takesWritten = new Dictionary<string, int>();
        readonly Liveness _liveness = new Liveness();
        State _state = State.Enrolling;
        Take _take;
        bool _tapArmed;
        double _levelDb = Levels.SilentDb;
        int _written;

        RecorderSession(SessionSetup setup, SessionWriter writer, int seed, IReadOnlyList<Prompt> order)
        {
            _setup = setup;
            _writer = writer;
            Seed = seed;
            _queue = new PromptQueue(order);
        }

        public string SessionId => _setup.SessionId;
        public string Folder => _writer.Folder;
        public Condition Condition => _setup.Condition;
        public int Seed { get; }
        public IReadOnlyList<Prompt> Order => _queue.Order;
        public bool CueDue => _state == State.Taking && _take.Capture.CueDue;

        public Stage Stage
        {
            get
            {
                switch (_state)
                {
                    case State.Enrolling: return Stage.Enrolling;
                    case State.Ready: return Stage.Ready;
                    case State.Review: return Stage.Review;
                    case State.Finished: return Stage.Finished;
                }
                TakeCapture c = _take.Capture;
                if (c.Cue < 0)
                    return Stage.Lead;
                return c.Done < 0 || c.Count < c.Done ? Stage.Speaking : Stage.Tail;
            }
        }

        // Writes the header into a new folder <sessionsRoot>/<session>. Refuses a bad
        // speaker id or number, game audio with no clip, and a folder already there.
        public static bool TryStart(string sessionsRoot, SessionSetup setup, DeviceFacts device, PromptList prompts,
            PinnedGrammar grammar, DateTime startedUtc, out RecorderSession session, out string refusal)
        {
            session = null;
            refusal = Refusal(setup);
            if (refusal != null)
                return false;
            int seed = PromptOrder.SeedFor(setup.Speaker);
            string header = new JsonWriter()
                .String("kind", "header")
                .Integer("schema", 1)
                .String("session", setup.SessionId)
                .String("speaker", setup.Speaker)
                .String("condition", StoreNames.Of(setup.Condition))
                .String("phase", StoreNames.Of(setup.Phase))
                .String("started", startedUtc.ToUniversalTime()
                    .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
                .String("device", device.Device ?? "")
                .String("os", device.Os ?? "")
                .String("package", device.Package ?? "")
                .String("recorder", RecorderVersion)
                .String("libvosk", device.Libvosk ?? "")
                .Raw("capture", CaptureJson)
                .String("grammarSha256", grammar.Sha256)
                .String("promptsSha256", prompts.Sha256)
                .Integer("seed", seed)
                .ToString();
            if (!SessionWriter.TryCreate(Path.Combine(sessionsRoot, setup.SessionId), header,
                    out SessionWriter writer, out refusal))
                return false;
            session = new RecorderSession(setup, writer, seed, PromptOrder.Shuffle(prompts.Prompts, seed));
            return true;
        }

        static string Refusal(SessionSetup s)
        {
            if (!IsSpeakerId(s.Speaker))
                return $"speaker id {s.Speaker} is not S and two or more digits";
            if (s.Number < 1)
                return "the session number starts at 1";
            if (s.Condition == Condition.GameAudio && string.IsNullOrEmpty(s.GameAudioClip))
                return "game audio needs a clip, and this build has none";
            if (s.Condition == Condition.GameAudio && !(s.GameAudioVolume >= 0 && s.GameAudioVolume <= 1))
                return "the game audio volume is 0 to 1";
            return null;
        }

        static bool IsSpeakerId(string speaker)
        {
            if (speaker == null || speaker.Length < 3 || speaker[0] != 'S')
                return false;
            for (int i = 1; i < speaker.Length; i++)
                if (speaker[i] < '0' || speaker[i] > '9')
                    return false;
            return true;
        }

        public SessionView View
        {
            get
            {
                Prompt prompt = _take?.Prompt ?? _queue.Current;
                return new SessionView
                {
                    Stage = Stage,
                    Session = SessionId,
                    PromptId = prompt?.Id,
                    PromptKind = prompt?.Kind ?? PromptKind.Phrase,
                    PromptLines = prompt?.Lines ?? Array.Empty<string>(),
                    PromptNumber = Math.Min(_queue.Position, _queue.Count),
                    PromptCount = _queue.Count,
                    TakeNumber = _take?.Number ?? (prompt == null ? 0 : NextTakeNumber(prompt)),
                    LevelDb = _levelDb,
                    LiveFrames = _liveness.LiveFrames,
                    CueDue = CueDue,
                    TapOverflow = _take?.TapOverflow ?? false,
                    RingOverflow = _take?.RingOverflow ?? false,
                    AtFloor = _take != null && _take.AtFloor,
                    LoudestDb = _take?.Levels.LoudestDb ?? Levels.SilentDb,
                    TakesWritten = _written,
                };
            }
        }

        public void SetTapArmed(bool armed) => _tapArmed = armed;

        // Samples drained from the tap. Enrollment reads them for liveness; a take
        // keeps them up to the end of its tail and drops the rest.
        public void Feed(float[] samples, int count)
        {
            switch (_state)
            {
                case State.Enrolling:
                    _liveness.Feed(samples, count, _tapArmed);
                    _levelDb = _liveness.LevelDb;
                    if (_liveness.Passed)
                        _state = State.Ready;
                    break;
                case State.Taking:
                    int used = _take.Capture.Append(samples, count);
                    _take.Levels.Add(samples, used, Levels.FloorDb);
                    _levelDb = _take.Levels.LastDb;
                    if (_take.Capture.Complete)
                        _state = State.Review;
                    break;
            }
        }

        public bool BeginTake()
        {
            if (_state != State.Ready)
                return false;
            Prompt prompt = _queue.Current;
            _take = new Take(prompt, NextTakeNumber(prompt));
            _state = State.Taking;
            return true;
        }

        // The adapter calls it when it shows the speak cue, once CueDue.
        public bool MarkCue() => _state == State.Taking && _take.Capture.MarkCue();

        public bool PressDone() => _state == State.Taking && _take.Capture.PressDone();

        // The tap's sticky flags, read after the take's last drain.
        public bool SetCaptureFlags(bool tapOverflow, bool ringOverflow)
        {
            if (_state != State.Taking && _state != State.Review)
                return false;
            _take.TapOverflow |= tapOverflow;
            _take.RingOverflow |= ringOverflow;
            return true;
        }

        // The tap overflowed, so it takes no more samples and the take can never
        // reach the end of its tail: it ends at what it captured and goes to review,
        // where its flag marks it invalid. Under 2 samples there is no cue < done <=
        // samples to write, so nothing is, and the prompt is presented again.
        public bool EndAtOverflow()
        {
            if (_state != State.Taking || !_take.TapOverflow)
                return false;
            if (_take.Capture.Count < 2)
            {
                Next(true);
                return true;
            }
            _take.Cut = _take.Capture.Count;
            _state = State.Review;
            return true;
        }

        // The game-audio clip restarted from its first sample now: at the take's
        // sample count so far.
        public bool MarkGameAudioStart()
        {
            if (_state != State.Taking)
                return false;
            _take.GameAudioStart = _take.Capture.Count;
            return true;
        }

        public void AddFinal(string text)
        {
            if (_state == State.Taking)
                _take.Finals.Add(text ?? "");
        }

        // An overflowed take is invalid, so its prompt is presented again.
        public bool Keep()
        {
            if (_state != State.Review)
                return false;
            Write("ok", null);
            Next(_take.Overflowed);
            return true;
        }

        public bool Redo(string reason)
        {
            if (_state != State.Review || reason == null || !Contains(StoreNames.RedoReasons, reason))
                return false;
            Write("redo", reason);
            Next(true);
            return true;
        }

        // The app paused or lost focus. A take in progress is cut and written at once
        // as redo / interrupted, and its prompt is presented again; a take under
        // review stays pending; enrollment must prove liveness again.
        public bool Interrupt()
        {
            switch (_state)
            {
                case State.Taking:
                    _take.Cut = _take.Capture.Count;
                    // Under 2 samples there is no cue < done <= samples to write.
                    if (_take.Cut >= 2)
                        Write("redo", StoreNames.Interrupted);
                    Next(true);
                    return true;
                case State.Enrolling:
                    _liveness.Reset();
                    return true;
                default:
                    return false;
            }
        }

        // Only between takes.
        public bool End()
        {
            if (_state != State.Ready && _state != State.Enrolling)
                return false;
            _state = State.Finished;
            return true;
        }

        int NextTakeNumber(Prompt prompt) =>
            (_takesWritten.TryGetValue(prompt.Id, out int written) ? written : 0) + 1;

        void Next(bool presentAgain)
        {
            _queue.After(presentAgain);
            _take = null;
            _state = _queue.Finished ? State.Finished : State.Ready;
        }

        void Write(string status, string reason)
        {
            TakeCapture c = _take.Capture;
            int samples = c.Count;
            int done = c.Done;
            int cue = c.Cue;
            if (_take.Cut.HasValue)
            {
                // Cut: done is the press when the cut came after it, else the cut;
                // a cue not shown before done is placed one sample before it.
                done = c.Done >= 0 && c.Done <= samples ? c.Done : samples;
                cue = c.Cue >= 0 && c.Cue < done ? c.Cue : done - 1;
            }
            string file = $"{SessionId}_{_take.Prompt.Id}_t{_take.Number}.wav";
            byte[] wav = TakeEncoder.Encode(c.Samples, samples, out int clipped);
            string record = new JsonWriter()
                .String("kind", "take")
                .String("prompt", _take.Prompt.Id)
                .Integer("take", _take.Number)
                .String("status", status)
                .String("reason", reason)
                .String("file", file)
                .Integer("samples", samples)
                .Integer("clipped", clipped)
                .Boolean("tapOverflow", _take.TapOverflow)
                .Boolean("ringOverflow", _take.RingOverflow)
                .Integer("cue", cue)
                .Integer("done", done)
                .Strings("finals", _take.Finals)
                .Raw("gameAudio", GameAudioJson())
                .Boolean("atFloor", _take.AtFloor)
                .IntegerOrNull("cut", _take.Cut)
                .ToString();
            _writer.WriteTake(file, wav, record);
            _takesWritten[_take.Prompt.Id] = _take.Number;
            _written++;
        }

        string GameAudioJson()
        {
            if (_setup.Condition != Condition.GameAudio)
                return null;
            return new JsonWriter()
                .String("clip", _setup.GameAudioClip)
                .Integer("start", _take.GameAudioStart)
                .Number("volume", _setup.GameAudioVolume)
                .ToString();
        }

        static bool Contains(IReadOnlyList<string> list, string value)
        {
            foreach (string item in list)
                if (item == value)
                    return true;
            return false;
        }
    }
}
