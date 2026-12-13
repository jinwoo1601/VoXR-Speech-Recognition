// ============================================================================
// Purpose:  The R5 recorder scene's app: keeps the live decode running for the
//           whole app with the pinned grammar, feeds the tap's audio and the
//           controller presses into Core's RecorderSession, loops the game-audio
//           clip, cuts a take when the app pauses or loses focus, and draws the
//           panel from the session's View
// Layer:    Assets.R5Recorder (host copy; not part of the package)
// Owns:     R5RecorderApp (MonoBehaviour)
// Depends:  VoxrSpeechRecogniser; RecorderSession, PromptList, PinnedGrammar,
//           SessionWriter (Core); R5Tap, R5Controls, R5Panel, R5SetupForm
// ============================================================================
using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.XR;
using VoXR;

// R5RecorderBuild writes the embedded fields below.
[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.R5Recorder.Editor")]

namespace R5Recorder
{
    [RequireComponent(typeof(VoxrSpeechRecogniser))]
    public sealed class R5RecorderApp : MonoBehaviour
    {
        const string Prefix = "[R5Recorder]";
        const string SessionsFolder = "r5-sessions";
        const float EndWindowSeconds = 2f;
        const float PlaceAfterSeconds = 1f;
        const string NoTap = "The tap did not arm: the recorder records only in its Quest build.";

        // Embedded by R5RecorderBuild; Awake checks each text against its hash.
        [SerializeField] internal string promptText;
        [SerializeField] internal string promptSha256;
        [SerializeField] internal string grammarText;
        [SerializeField] internal string grammarSha256;
        [SerializeField] internal string packageVersion;
        [SerializeField] internal string libvosk;
        [SerializeField] internal AudioClip gameAudioClip;
        [SerializeField] internal string gameAudioClipId;

        readonly R5Tap _tap = new R5Tap();
        readonly R5SetupForm _form = new R5SetupForm();
        readonly float[] _drain = new float[8192];
        VoxrSpeechRecogniser _recogniser;
        R5Controls _controls;
        R5Panel _panel;
        AudioSource _gameAudio;
        string _sessionsRoot;
        PromptList _prompts;
        PinnedGrammar _grammar;
        string _buildCheckFailure;
        RecorderSession _session;
        int _reasonCursor = -1;
        float _endPressedAt = float.NegativeInfinity;
        bool _placed;
        string _notice;
        string _recogniserError;
        bool _recognitionWanted;
        bool _grammarSet;
        bool _paused;
        bool _unfocused;
        bool _absent;
        bool _away;

        string ClipId => gameAudioClip != null ? gameAudioClipId : null;
        bool EndArmed => Time.unscaledTime - _endPressedAt <= EndWindowSeconds;

        string Status =>
            _recogniserError == null ? _notice
            : _notice == null ? _recogniserError
            : _notice + "   " + _recogniserError;

        static bool IsTake(Stage stage) => stage == Stage.Lead || stage == Stage.Speaking || stage == Stage.Tail;

        void Awake()
        {
            _recogniser = GetComponent<VoxrSpeechRecogniser>();
            _recogniser.OnFinalResult += OnFinal;
            _recogniser.OnError += OnRecogniserError;
            _controls = new R5Controls();
            _panel = R5Panel.Create();
            _gameAudio = gameObject.AddComponent<AudioSource>();
            _gameAudio.playOnAwake = false;
            _gameAudio.loop = true;
            _gameAudio.spatialBlend = 0f;
            _gameAudio.clip = gameAudioClip;
            _sessionsRoot = Path.Combine(Application.persistentDataPath, SessionsFolder);
            _buildCheckFailure = CheckEmbedded();
            if (_buildCheckFailure != null)
                Debug.LogError($"{Prefix} build check failed: {_buildCheckFailure}");
            else
                ProposeNumber();
        }

        async void Start()
        {
            _panel.Recenter();
            if (_buildCheckFailure != null)
                return;
            _recognitionWanted = true;
            try
            {
                await _recogniser.InitialiseAsync();
                if (this == null || !_recogniser.IsInitialised)
                    return;
                _recogniser.SetGrammar(_grammar.JsonText);
                _grammarSet = true;
                if (!_away)
                    _recogniser.StartRecognition();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        void OnDestroy()
        {
            if (_recogniser != null)
            {
                _recogniser.OnFinalResult -= OnFinal;
                _recogniser.OnError -= OnRecogniserError;
            }
            _controls?.Dispose();
            _tap.Disarm();
        }

        void Update()
        {
            WatchPresence();
            _controls.Update();
            if (_controls.Recenter || (!_placed && Time.unscaledTime >= PlaceAfterSeconds))
            {
                _placed = true;
                _panel.Recenter();
            }
            if (_buildCheckFailure == null)
            {
                if (_session == null)
                    UpdateSetup();
                else
                    UpdateSession();
            }
            Render();
        }

        void Render()
        {
            if (_buildCheckFailure != null)
                _panel.ShowMessage("Build check failed", _buildCheckFailure);
            else if (_session == null)
                _panel.ShowSetup(_form, ClipId, Status);
            else
                _panel.ShowSession(_session.View, _reasonCursor, EndArmed, Status);
        }

        // The only use of a final: into the take in progress, which writes it to its
        // record. Nothing the recogniser produces is shown, spoken or played.
        void OnFinal(string text) => _session?.AddFinal(text);

        void OnRecogniserError(VoxrBridgeErrorCode code, string message)
        {
            // The permission prompt takes focus, so Return and the runtime's permission
            // callback can both start recognition; the second start is refused harmlessly.
            if (code == VoxrBridgeErrorCode.AlreadyRunning)
            {
                Debug.Log($"{Prefix} recogniser error {code}: {message}");
                return;
            }
            _recogniserError = $"Recogniser error: {code}";
            Debug.Log($"{Prefix} recogniser error {code}: {message}");
        }

        string CheckEmbedded()
        {
            try
            {
                _prompts = PromptList.FromText(promptText);
                _grammar = PinnedGrammar.FromJsonText(grammarText);
            }
            catch (FormatException e)
            {
                return e.Message + ". Build the recorder again.";
            }
            if (_prompts.Sha256 != promptSha256)
                return $"the prompt list hashes to {_prompts.Sha256}, not the build's {promptSha256}. Build again.";
            if (_grammar.Sha256 != grammarSha256)
                return $"the grammar hashes to {_grammar.Sha256}, not the build's {grammarSha256}. Build again.";
            return null;
        }

        void ProposeNumber() =>
            _form.Propose(SessionWriter.NextNumber(_sessionsRoot, _form.Speaker, StoreNames.Of(_form.Condition)));

        void UpdateSetup()
        {
            if (_controls.StepY != 0)
                _form.Move(-_controls.StepY);
            if (_controls.StepX != 0 && _form.Change(_controls.StepX))
                ProposeNumber();
            if (_controls.Confirm)
                StartSession();
        }

        void StartSession()
        {
            SessionSetup setup = _form.ToSetup(ClipId);
            var device = new DeviceFacts(SystemInfo.deviceModel, SystemInfo.operatingSystem, packageVersion, libvosk);
            if (!RecorderSession.TryStart(_sessionsRoot, setup, device, _prompts, _grammar, DateTime.UtcNow,
                    out _session, out string refusal))
            {
                _notice = refusal;
                return;
            }
            _notice = null;
            _reasonCursor = -1;
            Debug.Log($"{Prefix} {_session.SessionId} started in {_session.Folder}");
            if (setup.Condition == Condition.GameAudio)
            {
                _gameAudio.volume = (float)setup.GameAudioVolume;
                _gameAudio.Play();
            }
            ArmTap();
        }

        void UpdateSession()
        {
            Stage before = _session.Stage;
            if (before == Stage.Enrolling || IsTake(before))
                Drain();
            // An overflowed tap takes no more samples: enrollment starts it again,
            // and a take ends at what it holds.
            if (!_away && before == Stage.Enrolling && _session.Stage == Stage.Enrolling && _tap.Overflowed)
                ArmTap();
            if (IsTake(before) && (_session.Stage == Stage.Review || _tap.Overflowed))
                EndCapture();
            Stage now = _session.Stage;
            if (before == Stage.Enrolling && now == Stage.Ready)
                DisarmTap();
            // The panel shows the cue when this frame renders.
            if (_session.CueDue)
                _session.MarkCue();

            switch (now)
            {
                case Stage.Enrolling:
                    if (EndPressedTwice())
                        EndSession();
                    break;
                case Stage.Ready:
                    if (_controls.Confirm)
                        BeginTake();
                    else if (EndPressedTwice())
                        EndSession();
                    break;
                case Stage.Speaking:
                    if (_controls.Done)
                        _session.PressDone();
                    break;
                case Stage.Review:
                    Review();
                    break;
                case Stage.Finished:
                    if (_gameAudio.isPlaying)
                        _gameAudio.Stop();
                    if (_controls.Confirm)
                    {
                        _session = null;
                        _notice = null;
                        ProposeNumber();
                    }
                    break;
            }
        }

        void BeginTake()
        {
            if (!_tap.Arm())
            {
                _notice = NoTap;
                return;
            }
            _session.SetTapArmed(true);
            _notice = null;
            _session.BeginTake();
            if (_session.Condition == Condition.GameAudio)
            {
                _gameAudio.Stop();
                _gameAudio.Play();
                _session.MarkGameAudioStart();
            }
        }

        void Review()
        {
            try
            {
                if (_reasonCursor < 0)
                {
                    if (_controls.Confirm)
                        _session.Keep();
                    else if (_controls.Back)
                        _reasonCursor = 0;
                    return;
                }
                if (_controls.StepY != 0)
                    _reasonCursor = Mathf.Clamp(_reasonCursor - _controls.StepY, 0, StoreNames.RedoReasons.Count - 1);
                if (_controls.Confirm)
                {
                    _session.Redo(StoreNames.RedoReasons[_reasonCursor]);
                    _reasonCursor = -1;
                }
                else if (_controls.Back)
                {
                    _reasonCursor = -1;
                }
            }
            catch (IOException e)
            {
                _notice = "Could not write the take: " + e.Message;
                Debug.LogException(e);
            }
        }

        bool EndPressedTwice()
        {
            if (!_controls.End)
                return false;
            if (EndArmed)
            {
                _endPressedAt = float.NegativeInfinity;
                return true;
            }
            _endPressedAt = Time.unscaledTime;
            return false;
        }

        void EndSession()
        {
            _session.End();
            DisarmTap();
        }

        void ArmTap()
        {
            if (!_tap.Arm())
                _notice = NoTap;
            _session.SetTapArmed(_tap.IsArmed);
        }

        void DisarmTap()
        {
            _tap.Disarm();
            _session.SetTapArmed(false);
        }

        void Drain()
        {
            int n;
            while ((n = _tap.Drain(_drain)) > 0)
                _session.Feed(_drain, n);
        }

        // The take is complete, or the tap overflowed and ends it: what drains after
        // the disarm is past its tail or the last the tap holds, and the flags are
        // read after that last drain, as the tap's contract asks.
        void EndCapture()
        {
            _tap.Disarm();
            Drain();
            _session.SetCaptureFlags(_tap.Overflowed, _tap.RingOverflowed);
            if (IsTake(_session.Stage))
                _session.EndAtOverflow();
        }

        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            Reconcile();
        }

        // The Quest system menu takes focus without pausing.
        void OnApplicationFocus(bool focused)
        {
            _unfocused = !focused;
            Reconcile();
        }

        // A short doff on Quest 3 only blanks the display: the app gets neither a
        // pause nor a focus loss (A15, 2026-12-13), so the headset's user presence
        // counts as leaving too. A headset that does not report presence changes nothing.
        void WatchPresence()
        {
            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid || !head.TryGetFeatureValue(CommonUsages.userPresence, out bool present))
                return;
            if (_absent == !present)
                return;
            _absent = !present;
            Debug.Log($"{Prefix} user presence {(present ? "returned" : "lost")}");
            Reconcile();
        }

        void Reconcile()
        {
            bool away = _paused || _unfocused || _absent;
            if (away == _away)
                return;
            _away = away;
            if (away)
                Leave();
            else
                Return();
        }

        // A take in progress is cut and kept as redo / interrupted; its prompt comes
        // back on return. Recognition stops, as VoxrPushToTalkController does on pause,
        // after the last drain, so its last finals land in the cut take.
        void Leave()
        {
            bool cutting = _session != null && IsTake(_session.Stage);
            if (cutting)
            {
                Drain();
                _tap.Disarm();
                Drain();
                _session.SetCaptureFlags(_tap.Overflowed, _tap.RingOverflowed);
            }
            if (_recogniser.IsRecognising)
                _recogniser.StopRecognition();
            if (_session == null || !(cutting || _session.Stage == Stage.Enrolling))
                return;
            DisarmTap();
            int written = _session.View.TakesWritten;
            try
            {
                _session.Interrupt();
            }
            catch (IOException e)
            {
                _notice = "Could not write the cut take: " + e.Message;
                Debug.LogException(e);
                return;
            }
            if (_session.View.TakesWritten > written)
                _notice = "The take was cut and kept as a redo (interrupted). The prompt comes back.";
        }

        void Return()
        {
            if (_recognitionWanted && _grammarSet && !_recogniser.IsRecognising)
                _recogniser.StartRecognition();
            if (_session != null && _session.Stage == Stage.Enrolling)
                ArmTap();
        }
    }
}
