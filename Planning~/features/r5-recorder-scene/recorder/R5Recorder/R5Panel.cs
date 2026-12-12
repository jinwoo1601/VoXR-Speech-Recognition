// ============================================================================
// Purpose:  The in-headset panel, a world-space canvas built in code: the setup
//           fields, and each session screen drawn from Core's SessionView alone
// Layer:    Assets.R5Recorder (host copy; not part of the package)
// Owns:     R5Panel (class)
// Depends:  SessionView, R5SetupForm, UnityEngine.UI
// ============================================================================
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace R5Recorder
{
    sealed class R5Panel
    {
        const float Distance = 1.0f;
        const float BelowEyes = 0.1f;
        const float Width = 1000f;
        const float Height = 780f;
        const float MetresPerUnit = 0.0006f;
        const float Margin = 30f;
        const double MeterFloorDb = -80;
        const string EndAgain = "Press Y again to end the session";

        static readonly Color Background = new Color(0.05f, 0.06f, 0.08f, 0.92f);
        static readonly Color Bright = Color.white;
        static readonly Color Dim = new Color(0.5f, 0.5f, 0.55f);
        static readonly Color Warning = new Color(1f, 0.72f, 0.25f);
        static readonly Color MeterColour = new Color(0.3f, 0.85f, 0.45f);

        readonly Transform _root;
        readonly Text _title;
        readonly Text _cue;
        readonly Text _prompt;
        readonly Text _detail;
        readonly Text _footer;
        readonly Text _status;
        readonly GameObject _meter;
        readonly RectTransform _meterFill;

        R5Panel(Transform root, Font font)
        {
            _root = root;
            _title = MakeText(root, "Title", font, 20, 60, 34, FontStyle.Normal);
            _cue = MakeText(root, "Cue", font, 90, 90, 64, FontStyle.Bold);
            _prompt = MakeText(root, "Prompt", font, 190, 270, 52, FontStyle.Normal);
            _detail = MakeText(root, "Detail", font, 520, 150, 32, FontStyle.Normal);
            _footer = MakeText(root, "Footer", font, 675, 45, 30, FontStyle.Normal);
            _status = MakeText(root, "Status", font, 725, 45, 28, FontStyle.Normal);
            _status.color = Warning;

            _meter = MakeImage(root, "Meter", new Color(0.2f, 0.2f, 0.22f));
            var meterRect = (RectTransform)_meter.transform;
            meterRect.anchorMin = meterRect.anchorMax = new Vector2(0.5f, 1f);
            meterRect.pivot = new Vector2(0.5f, 1f);
            meterRect.anchoredPosition = new Vector2(0, -470);
            meterRect.sizeDelta = new Vector2(Width - 4 * Margin, 30);
            _meterFill = (RectTransform)MakeImage(meterRect, "Fill", MeterColour).transform;
            _meterFill.anchorMin = Vector2.zero;
            _meterFill.offsetMin = _meterFill.offsetMax = Vector2.zero;
        }

        public static R5Panel Create()
        {
            var go = new GameObject("R5Panel", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(Width, Height);
            rect.localScale = Vector3.one * MetresPerUnit;
            var background = (RectTransform)MakeImage(rect, "Background", Background).transform;
            background.anchorMin = Vector2.zero;
            background.anchorMax = Vector2.one;
            background.offsetMin = background.offsetMax = Vector2.zero;
            return new R5Panel(go.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        }

        // About 1 m ahead of the head, level, facing it.
        public void Recenter()
        {
            Camera head = Camera.main;
            if (head == null)
                return;
            Vector3 forward = head.transform.forward;
            forward.y = 0;
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            forward.Normalize();
            _root.position = head.transform.position + forward * Distance + Vector3.down * BelowEyes;
            _root.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        // One screen: every text on the panel, and the level when the meter shows.
        struct Screen
        {
            public string Title;
            public string Cue;
            public string Prompt;
            public bool PromptDim;
            public bool PromptLeft;
            public string Detail;
            public bool DetailWarns;
            public string Footer;
            public string Status;
            public double? LevelDb;
        }

        public void ShowMessage(string title, string body) => Show(new Screen { Title = title, Prompt = body });

        public void ShowSetup(R5SetupForm form, string clipId, string status)
        {
            var fields = new StringBuilder();
            foreach (SetupField field in form.Fields)
            {
                if (fields.Length > 0)
                    fields.Append('\n');
                fields.Append(field == form.Selected ? "> " : "   ");
                switch (field)
                {
                    case SetupField.Speaker:
                        fields.Append("Speaker: ").Append(form.Speaker);
                        break;
                    case SetupField.Condition:
                        fields.Append("Condition: ").Append(StoreNames.Of(form.Condition));
                        break;
                    case SetupField.Phase:
                        fields.Append("Phase: ").Append(StoreNames.Of(form.Phase));
                        break;
                    case SetupField.Number:
                        fields.Append("Session: ").Append(form.Number)
                            .Append("   (").Append(form.ToSetup(null).SessionId).Append(')');
                        break;
                    case SetupField.Volume:
                        fields.Append("Game audio volume: ")
                            .Append((form.VolumeTenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture));
                        break;
                }
            }
            Show(new Screen
            {
                Title = "R5 recorder: new session",
                Prompt = fields.ToString(),
                PromptLeft = true,
                Detail = clipId != null ? "Game-audio clip: " + clipId : "No game-audio clip in this build",
                Footer = "Stick up/down: choose   left/right: change   A: start",
                Status = status,
            });
        }

        // Draws a session screen from the View alone, which holds nothing the
        // recogniser produced.
        public void ShowSession(SessionView v, int reasonCursor, bool endArmed, string status)
        {
            string lines = string.Join("\n", v.PromptLines);
            string endHint = endArmed ? EndAgain : "Y twice: end the session";
            var screen = new Screen
            {
                Title = $"{v.Session}    prompt {v.PromptNumber} of {v.PromptCount}    take {v.TakeNumber}",
                Status = status,
            };
            switch (v.Stage)
            {
                case Stage.Enrolling:
                    screen.Cue = "Say a few words";
                    screen.Detail = $"Checking the mic: {v.LiveFrames} of {Liveness.FramesNeeded} live frames. "
                        + "If the level stays at the floor, take the headset off and on.";
                    screen.Footer = endHint;
                    screen.LevelDb = v.LevelDb;
                    break;
                case Stage.Ready:
                    screen.Cue = "Ready";
                    screen.Detail = $"{v.TakesWritten} take(s) written";
                    screen.Footer = "A: begin the take   " + endHint;
                    break;
                case Stage.Lead:
                    screen.Cue = "Get ready";
                    screen.Prompt = lines;
                    screen.PromptDim = true;
                    screen.LevelDb = v.LevelDb;
                    break;
                case Stage.Speaking:
                    bool silent = v.PromptKind == PromptKind.Silence;
                    screen.Cue = silent ? "" : "Speak now";
                    screen.Prompt = lines;
                    screen.Footer = silent ? "" : "Trigger: done";
                    screen.LevelDb = v.LevelDb;
                    break;
                case Stage.Tail:
                    screen.Cue = "Hold still";
                    screen.Prompt = lines;
                    screen.PromptDim = true;
                    screen.LevelDb = v.LevelDb;
                    break;
                case Stage.Review:
                    screen.Cue = "Keep or redo?";
                    screen.Prompt = lines;
                    screen.PromptDim = true;
                    screen.Detail = reasonCursor < 0 ? Warnings(v) : Reasons(reasonCursor);
                    screen.DetailWarns = reasonCursor < 0;
                    screen.Footer = reasonCursor < 0
                        ? "A: keep   B: redo"
                        : "Stick: choose   A: redo for this reason   B: back";
                    break;
                default:
                    screen.Title = v.Session;
                    screen.Cue = "Session finished";
                    screen.Detail = $"{v.TakesWritten} take(s) written";
                    screen.Footer = "A: new session";
                    break;
            }
            Show(screen);
        }

        // The take's capture flags and its floor level; never what was heard.
        static string Warnings(SessionView v)
        {
            var sb = new StringBuilder();
            if (v.TapOverflow || v.RingOverflow)
                sb.Append("Capture overflowed: this take is invalid, and the prompt comes back.");
            if (v.AtFloor)
                sb.Append(sb.Length > 0 ? "\n" : "").Append("The level stayed at the floor (")
                    .Append(v.LoudestDb.ToString("0", CultureInfo.InvariantCulture))
                    .Append(" dBFS). Check the mic.");
            return sb.ToString();
        }

        static string Reasons(int cursor)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < StoreNames.RedoReasons.Count; i++)
                sb.Append(i > 0 ? "\n" : "").Append(i == cursor ? "> " : "   ")
                    .Append(StoreNames.RedoReasons[i].Replace('-', ' '));
            return sb.ToString();
        }

        void Show(Screen s)
        {
            _title.text = s.Title ?? "";
            _cue.text = s.Cue ?? "";
            _prompt.text = s.Prompt ?? "";
            _prompt.color = s.PromptDim ? Dim : Bright;
            _prompt.alignment = s.PromptLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            _detail.text = s.Detail ?? "";
            _detail.color = s.DetailWarns ? Warning : Bright;
            _footer.text = s.Footer ?? "";
            _status.text = s.Status ?? "";
            _meter.SetActive(s.LevelDb.HasValue);
            if (s.LevelDb.HasValue)
                _meterFill.anchorMax =
                    new Vector2(Mathf.Clamp01((float)((s.LevelDb.Value - MeterFloorDb) / -MeterFloorDb)), 1f);
        }

        static Text MakeText(Transform parent, string name, Font font, float top, float height, int size, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -top);
            rect.sizeDelta = new Vector2(-2 * Margin, height);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Bright;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static GameObject MakeImage(Transform parent, string name, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>().color = colour;
            return go;
        }
    }
}
