// ============================================================================
// Purpose:  The prompt list as the recorder reads it, its text with every CRLF
//           replaced by LF, that text's SHA-256 (the header's promptsSha256), and
//           what the panel shows for each prompt
// Layer:    R5Recorder.Core
// Owns:     PromptKind (enum), Prompt, PromptList (classes)
// Depends:  Json, Digest
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;

namespace R5Recorder
{
    public enum PromptKind
    {
        Phrase,
        Split,
        Silence,
    }

    public sealed class Prompt
    {
        public const string PauseCue = "(pause)";
        public const string SilenceLine = "Stay silent";

        public readonly string Id;
        public readonly PromptKind Kind;
        public readonly string Text;
        public readonly IReadOnlyList<string> Segments;
        public readonly double SilenceSeconds;

        // What the panel shows: the phrase as one line, the split prompt's segments
        // as their own lines with a pause cue between them, or "Stay silent".
        public readonly IReadOnlyList<string> Lines;

        Prompt(string id, PromptKind kind, string text, IReadOnlyList<string> segments, double silenceSeconds,
            IReadOnlyList<string> lines)
        {
            Id = id;
            Kind = kind;
            Text = text;
            Segments = segments;
            SilenceSeconds = silenceSeconds;
            Lines = lines;
        }

        internal static Prompt Phrase(string id, string text) =>
            new Prompt(id, PromptKind.Phrase, text, Array.Empty<string>(), 0, new[] { text });

        internal static Prompt Split(string id, IReadOnlyList<string> segments)
        {
            var lines = new List<string>();
            foreach (string segment in segments)
            {
                if (lines.Count > 0)
                    lines.Add(PauseCue);
                lines.Add(segment);
            }
            return new Prompt(id, PromptKind.Split, null, segments, 0, lines);
        }

        internal static Prompt Silence(string id, double seconds) =>
            new Prompt(id, PromptKind.Silence, null, Array.Empty<string>(), seconds, new[] { SilenceLine });
    }

    public sealed class PromptList
    {
        // The file's text with every CRLF replaced by LF: what the build embeds.
        public readonly string Text;

        // SHA-256 of Text's UTF-8 bytes; equals the assembler's promptsSha256.
        public readonly string Sha256;

        public readonly IReadOnlyList<Prompt> Prompts;

        PromptList(string text, string sha256, IReadOnlyList<Prompt> prompts)
        {
            Text = text;
            Sha256 = sha256;
            Prompts = prompts;
        }

        public static PromptList FromFileBytes(byte[] fileBytes)
        {
            byte[] lf = WithLineFeeds(fileBytes);
            if (lf.Length >= 3 && lf[0] == 0xEF && lf[1] == 0xBB && lf[2] == 0xBF)
                throw new FormatException("the prompt list starts with a byte-order mark");
            string text;
            try
            {
                text = Digest.Utf8.GetString(lf);
            }
            catch (ArgumentException e)
            {
                throw new FormatException("the prompt list is not UTF-8: " + e.Message);
            }
            return new PromptList(text, Digest.Sha256Hex(lf), ParsePrompts(text));
        }

        public static PromptList FromText(string lfText) => FromFileBytes(Digest.Utf8.GetBytes(lfText ?? ""));

        static byte[] WithLineFeeds(byte[] bytes)
        {
            var output = new MemoryStream(bytes.Length);
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == (byte)'\r' && i + 1 < bytes.Length && bytes[i + 1] == (byte)'\n')
                    continue;
                output.WriteByte(bytes[i]);
            }
            return output.ToArray();
        }

        static IReadOnlyList<Prompt> ParsePrompts(string text)
        {
            if (!(Json.Parse(text) is Dictionary<string, object> root)
                || !root.TryGetValue("prompts", out object listed)
                || !(listed is List<object> items)
                || items.Count == 0)
                throw new FormatException("the prompt list is not {\"prompts\": [...]} with at least one prompt");

            var prompts = new List<Prompt>();
            var ids = new HashSet<string>();
            foreach (object item in items)
            {
                Prompt prompt = ParsePrompt(item as Dictionary<string, object>);
                if (!ids.Add(prompt.Id))
                    throw new FormatException($"prompt {prompt.Id} is listed twice");
                prompts.Add(prompt);
            }
            return prompts;
        }

        static Prompt ParsePrompt(Dictionary<string, object> p)
        {
            if (p == null || !(p.TryGetValue("id", out object idValue) && idValue is string id) || !IsFileSafe(id))
                throw new FormatException("a prompt has no id of letters, digits, '_' and '-'");
            int forms = (p.ContainsKey("text") ? 1 : 0) + (p.ContainsKey("segments") ? 1 : 0)
                + (p.ContainsKey("silenceSeconds") ? 1 : 0);
            if (forms != 1)
                throw new FormatException($"prompt {id} needs exactly one of text, segments, silenceSeconds");

            if (p.TryGetValue("text", out object textValue))
                return textValue is string text && text.Length > 0
                    ? Prompt.Phrase(id, text)
                    : throw new FormatException($"prompt {id}: text is not a non-empty string");

            if (p.TryGetValue("segments", out object segmentsValue))
            {
                var segments = new List<string>();
                if (segmentsValue is List<object> list)
                    foreach (object s in list)
                        if (s is string segment && segment.Length > 0)
                            segments.Add(segment);
                if (!(segmentsValue is List<object> all) || segments.Count != all.Count || segments.Count < 2)
                    throw new FormatException($"prompt {id}: segments is not two or more non-empty strings");
                return Prompt.Split(id, segments);
            }

            return p["silenceSeconds"] is double seconds && seconds > 0
                ? Prompt.Silence(id, seconds)
                : throw new FormatException($"prompt {id}: silenceSeconds is not a positive number");
        }

        static bool IsFileSafe(string id)
        {
            if (id.Length == 0)
                return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-'))
                    return false;
            return true;
        }
    }
}
