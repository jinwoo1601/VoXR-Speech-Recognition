// ============================================================================
// Purpose:  The harness's pinned grammar (NativeBridge~/harness/expectations.json),
//           the exact JSON text the live decode is given, and its SHA-256 (the
//           header's grammarSha256)
// Layer:    R5Recorder.Core
// Owns:     PinnedGrammar (class)
// Depends:  Json, Digest
// ============================================================================
using System;
using System.Collections.Generic;
using System.Text;

namespace R5Recorder
{
    public sealed class PinnedGrammar
    {
        public readonly IReadOnlyList<string> Entries;

        // The list as Python's json.dumps writes it, so its hash equals the
        // assembler's sha256(json.dumps(grammar)).
        public readonly string JsonText;

        public readonly string Sha256;

        PinnedGrammar(IReadOnlyList<string> entries, string jsonText)
        {
            Entries = entries;
            JsonText = jsonText;
            Sha256 = Digest.Sha256Hex(jsonText);
        }

        public static PinnedGrammar FromExpectations(string expectationsJson)
        {
            if (!(Json.Parse(expectationsJson) is Dictionary<string, object> root)
                || !root.TryGetValue("grammar", out object grammar))
                throw new FormatException("expectations.json has no grammar");
            return FromList(grammar);
        }

        // The text embedded in the scene: it must already be in the pinned form, so
        // the text handed to the bridge is the text whose hash the header carries.
        public static PinnedGrammar FromJsonText(string jsonText)
        {
            PinnedGrammar grammar = FromList(Json.Parse(jsonText));
            if (grammar.JsonText != jsonText)
                throw new FormatException("the grammar text is not in the pinned json.dumps form");
            return grammar;
        }

        static PinnedGrammar FromList(object value)
        {
            if (!(value is List<object> list) || list.Count == 0)
                throw new FormatException("the grammar is not a non-empty list");
            var entries = new List<string>(list.Count);
            var sb = new StringBuilder("[");
            foreach (object item in list)
            {
                if (!(item is string entry))
                    throw new FormatException("a grammar entry is not a string");
                if (entries.Count > 0)
                    sb.Append(", ");
                sb.Append(Json.Quote(entry));
                entries.Add(entry);
            }
            return new PinnedGrammar(entries, sb.Append(']').ToString());
        }
    }
}
