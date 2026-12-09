// ============================================================================
// Purpose:  The rig's grammar file (--grammar-file): a JSON grammar whose keys mirror VoxrSlotAsset and VoxrCommandAsset, read strictly into the definitions their ToDefinition builds, and the loader's known-value checks that --check runs
// Layer:    Planning.AbRig
// Owns:     GrammarFile (internal static class)
// Depends:  JoinedInput, Program, VoxrCommandParser, VoxrSlotDefinition, VoxrCommandDefinition, VoxrSlotType
// ============================================================================
// Optional keys take the asset field's own default, and, as in the assets, a NumberSequence
// slot ignores values and aliases and an Enumerated slot ignores minWords and maxWords, so a
// file transcribed field by field from an asset loads as the asset would. Slots and commands
// keep their order: registration order is the parser's final selection tie-break.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using VoXR.Commands;

namespace AbRig
{
    static class GrammarFile
    {
        internal static (VoxrSlotDefinition[] Slots, VoxrCommandDefinition[] Commands) Load(string path)
        {
            if (!File.Exists(path))
                throw Stop("grammar file " + path, "no such file");
            string json;
            try
            {
                json = File.ReadAllText(path, JoinedInput.StrictUtf8);
            }
            catch (Exception e)
                when (e is IOException || e is UnauthorizedAccessException || e is DecoderFallbackException)
            {
                throw Stop("grammar file " + path, "unreadable: " + e.Message);
            }
            return Parse(json, path);
        }

        internal static (VoxrSlotDefinition[] Slots, VoxrCommandDefinition[] Commands) Parse(string json, string label)
        {
            string at = "grammar file " + label;
            JsonElement root;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                root = doc.RootElement.Clone();
            }
            catch (JsonException e)
            {
                throw Stop(at, e.LineNumber.HasValue ? "not JSON at line " + Int((int)e.LineNumber.Value + 1) : "not JSON");
            }
            Dictionary<string, JsonElement> top = Keys(root, at, "slots", "commands");
            JsonElement[] slotList = List(top, "slots", at) ?? throw Stop(at, "no key \"slots\"");
            JsonElement[] commandList = List(top, "commands", at) ?? throw Stop(at, "no key \"commands\"");

            var slots = new VoxrSlotDefinition[slotList.Length];
            var declared = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < slotList.Length; i++)
            {
                string where = Entry(at, "slots", i, slotList[i], "slotName");
                slots[i] = Slot(slotList[i], where);
                if (!declared.TryAdd(slots[i].Name, i))
                    throw Stop(where, "slotName also names slots[" + Int(declared[slots[i].Name]) + "]");
            }

            var commands = new VoxrCommandDefinition[commandList.Length];
            for (int i = 0; i < commandList.Length; i++)
                commands[i] = Command(commandList[i], Entry(at, "commands", i, commandList[i], "intent"), declared);
            return (slots, commands);
        }

        static VoxrSlotDefinition Slot(JsonElement entry, string at)
        {
            Dictionary<string, JsonElement> keys = Keys(entry, at, "slotName", "slotType", "values", "aliases", "minWords", "maxWords");
            string name = Text(keys, "slotName", at);
            string type = Text(keys, "slotType", at);
            string[] values = Strings(keys, "values", at) ?? Array.Empty<string>();
            Dictionary<string, string> aliases = Aliases(keys, at);
            int minWords = Integer(keys, "minWords", 1, at);
            int maxWords = Integer(keys, "maxWords", 3, at);

            if (name.Length == 0)
                throw Stop(at, "slotName is empty");
            if (type == nameof(VoxrSlotType.NumberSequence))
            {
                if (minWords < 1)
                    throw Stop(at, "minWords " + Int(minWords) + " is below 1");
                if (maxWords < minWords)
                    throw Stop(at, "maxWords " + Int(maxWords) + " is below minWords " + Int(minWords));
                return VoxrSlotDefinition.NumberSequence(name, minWords, maxWords);
            }
            if (type != nameof(VoxrSlotType.Enumerated))
                throw Stop(at, "slotType \"" + type + "\" is not Enumerated or NumberSequence");
            return new VoxrSlotDefinition(name, values, aliases);
        }

        // As VoxrSlotAsset.ToDefinition: null when there are none, and a repeated variant keeps
        // its last canonical.
        static Dictionary<string, string> Aliases(Dictionary<string, JsonElement> keys, string at)
        {
            JsonElement[] list = List(keys, "aliases", at);
            if (list == null || list.Length == 0)
                return null;
            var aliases = new Dictionary<string, string>(list.Length, StringComparer.Ordinal);
            for (int i = 0; i < list.Length; i++)
            {
                string where = at + ": aliases[" + Int(i) + "]";
                Dictionary<string, JsonElement> pair = Keys(list[i], where, "variant", "canonical");
                string variant = Text(pair, "variant", where);
                aliases[variant] = Text(pair, "canonical", where);
            }
            return aliases;
        }

        static VoxrCommandDefinition Command(JsonElement entry, string at, Dictionary<string, int> declared)
        {
            Dictionary<string, JsonElement> keys = Keys(entry, at, "intent", "patterns", "allowPartialMatch", "requiresConfirmation");
            string intent = Text(keys, "intent", at);
            string[] patterns = Strings(keys, "patterns", at) ?? throw Stop(at, "no key \"patterns\"");
            bool allowPartialMatch = Boolean(keys, "allowPartialMatch", at);
            bool requiresConfirmation = Boolean(keys, "requiresConfirmation", at);

            if (intent.Length == 0)
                throw Stop(at, "intent is empty");
            if (patterns.Length == 0)
                throw Stop(at, "no patterns");
            var tokens = new string[patterns.Length][];
            for (int i = 0; i < patterns.Length; i++)
            {
                string where = at + ": patterns[" + Int(i) + "] \"" + patterns[i] + "\"";
                tokens[i] = patterns[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tokens[i].Length == 0)
                    throw Stop(where, "empty");
                foreach (string token in tokens[i])
                {
                    string slot = SlotName(token);
                    if (slot != null && !declared.ContainsKey(slot))
                        throw Stop(where, token + " names no declared slot");
                }
            }
            return new VoxrCommandDefinition(intent, tokens, allowPartialMatch, requiresConfirmation);
        }

        // VoxrCommandParser.ParseSlotElement's rule, which is private: braced and at least three
        // characters, a "?" after the brace dropped from the name.
        static string SlotName(string token)
        {
            if (token.Length < 3 || token[0] != '{' || token[^1] != '}')
                return null;
            return token[1] == '?' ? token[2..^1] : token[1..^1];
        }

        static string Entry(string at, string list, int i, JsonElement entry, string nameKey) =>
            at + ": " + list + "[" + Int(i) + "]"
            + (
                entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty(nameKey, out JsonElement name)
                && name.ValueKind == JsonValueKind.String
                    ? " (\"" + name.GetString() + "\")"
                    : ""
            );

        static Dictionary<string, JsonElement> Keys(JsonElement obj, string at, params string[] known)
        {
            if (obj.ValueKind != JsonValueKind.Object)
                throw Stop(at, "not a JSON object");
            var keys = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonProperty p in obj.EnumerateObject())
            {
                if (Array.IndexOf(known, p.Name) < 0)
                    throw Stop(at, "unknown key \"" + p.Name + "\"");
                if (!keys.TryAdd(p.Name, p.Value))
                    throw Stop(at, "key \"" + p.Name + "\" given twice");
            }
            return keys;
        }

        static string Text(Dictionary<string, JsonElement> keys, string key, string at)
        {
            if (!keys.TryGetValue(key, out JsonElement v))
                throw Stop(at, "no key \"" + key + "\"");
            return v.ValueKind == JsonValueKind.String ? v.GetString() : throw NotA(at, key, "a string");
        }

        static int Integer(Dictionary<string, JsonElement> keys, string key, int absent, string at)
        {
            if (!keys.TryGetValue(key, out JsonElement v))
                return absent;
            return v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : throw NotA(at, key, "an integer");
        }

        static bool Boolean(Dictionary<string, JsonElement> keys, string key, string at)
        {
            if (!keys.TryGetValue(key, out JsonElement v))
                return false;
            return v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw NotA(at, key, "a boolean");
        }

        static JsonElement[] List(Dictionary<string, JsonElement> keys, string key, string at)
        {
            if (!keys.TryGetValue(key, out JsonElement v))
                return null;
            if (v.ValueKind != JsonValueKind.Array)
                throw NotA(at, key, "an array");
            var items = new List<JsonElement>(v.EnumerateArray());
            return items.ToArray();
        }

        static string[] Strings(Dictionary<string, JsonElement> keys, string key, string at)
        {
            JsonElement[] items = List(keys, key, at);
            return items == null
                ? null
                : Array.ConvertAll(items, e => e.ValueKind == JsonValueKind.String ? e.GetString() : throw NotA(at, key, "an array of strings"));
        }

        static JoinedInput.Stop NotA(string at, string key, string what) => Stop(at, "key \"" + key + "\" is not " + what);

        static JoinedInput.Stop Stop(string at, string what) => new JoinedInput.Stop(2, at + ": " + what);

        static string Int(int n) => n.ToString(CultureInfo.InvariantCulture);

        // Every field of every definition, one entry per " / ", for the checks to compare.
        static string Describe((VoxrSlotDefinition[] Slots, VoxrCommandDefinition[] Commands) grammar)
        {
            var entries = new List<string>();
            foreach (VoxrSlotDefinition s in grammar.Slots)
            {
                var aliases = new List<string>();
                if (s.Aliases != null)
                    foreach (KeyValuePair<string, string> a in s.Aliases)
                        aliases.Add(a.Key + ">" + a.Value);
                aliases.Sort(StringComparer.Ordinal);
                entries.Add(
                    "slot " + s.Name + " " + s.Type
                        + " values [" + string.Join("|", s.Values) + "]"
                        + " aliases " + (s.Aliases == null ? "none" : "[" + string.Join("|", aliases) + "]")
                        + " words " + Int(s.MinWords) + "-" + Int(s.MaxWords)
                );
            }
            foreach (VoxrCommandDefinition c in grammar.Commands)
                entries.Add(
                    "command " + c.Intent
                        + " patterns " + string.Join(" ", Array.ConvertAll(c.Patterns, p => "[" + string.Join("|", p) + "]"))
                        + " partial " + c.AllowPartialMatch
                        + " confirm " + c.RequiresConfirmation
                );
            return string.Join(" / ", entries);
        }

        static string Printed((VoxrSlotDefinition[] Slots, VoxrCommandDefinition[] Commands) grammar) =>
            VoxrCommandParser.GenerateGrammarJson(grammar.Slots, grammar.Commands, Program.FollowUpWords());

        static string Caught(Func<string> f)
        {
            try
            {
                return f();
            }
            catch (JoinedInput.Stop stop)
            {
                return "stop " + Int(stop.Code) + ": " + stop.Lines[0];
            }
        }

        internal static int Check()
        {
            int failed = 0;
            void Expect(string what, string got, string want)
            {
                bool ok = got == want;
                if (!ok)
                    failed++;
                Console.Out.WriteLine((ok ? "PASS  " : "FAIL  ") + "grammar file: " + what + (ok ? "" : ": got " + got + " ; want " + want));
            }
            string Parsed(string json) => Caught(() => Describe(Parse(json, "t.json")));

            Expect(
                "every key set maps to its field",
                Parsed(
                    """
                    { "slots": [
                        { "slotName": "ship", "slotType": "Enumerated", "values": ["alpha one", "bravo"],
                          "aliases": [{ "variant": "alpha", "canonical": "alpha one" }, { "variant": "b", "canonical": "bravo" }],
                          "minWords": 2, "maxWords": 5 },
                        { "slotName": "range", "slotType": "NumberSequence", "values": ["ten"],
                          "aliases": [{ "variant": "a", "canonical": "ten" }], "minWords": 2, "maxWords": 4 } ],
                      "commands": [
                        { "intent": "engage", "patterns": ["engage {ship}", " fire  ?now at {?range} "],
                          "allowPartialMatch": true, "requiresConfirmation": true } ] }
                    """
                ),
                "slot ship Enumerated values [alpha one|bravo] aliases [alpha>alpha one|b>bravo] words 0-0"
                    + " / slot range NumberSequence values [] aliases none words 2-4"
                    + " / command engage patterns [engage|{ship}] [fire|?now|at|{?range}] partial True confirm True"
            );
            Expect(
                "optional keys omitted take the asset defaults",
                Parsed(
                    """
                    { "slots": [{ "slotName": "ship", "slotType": "Enumerated" }, { "slotName": "range", "slotType": "NumberSequence" }],
                      "commands": [{ "intent": "stop", "patterns": ["stop"] }] }
                    """
                ),
                "slot ship Enumerated values [] aliases none words 0-0"
                    + " / slot range NumberSequence values [] aliases none words 1-3"
                    + " / command stop patterns [stop] partial False confirm False"
            );
            Expect(
                "slot and command order kept",
                Parsed(
                    """
                    { "slots": [{ "slotName": "zulu", "slotType": "NumberSequence" }, { "slotName": "alpha", "slotType": "NumberSequence" }],
                      "commands": [{ "intent": "c", "patterns": ["c {zulu}"] }, { "intent": "a", "patterns": ["a"] }, { "intent": "b", "patterns": ["b"] }] }
                    """
                ),
                "slot zulu NumberSequence values [] aliases none words 1-3"
                    + " / slot alpha NumberSequence values [] aliases none words 1-3"
                    + " / command c patterns [c|{zulu}] partial False confirm False"
                    + " / command a patterns [a] partial False confirm False"
                    + " / command b patterns [b] partial False confirm False"
            );

            const string Ship = "{ \"slotName\": \"ship\", \"slotType\": \"Enumerated\", \"values\": [\"bravo\"] }";
            (string What, string Json, string Want)[] refusals =
            {
                ("not JSON", "{ \"slots\": [ }", "not JSON at line 1"),
                ("a top level not an object", "[]", "not a JSON object"),
                ("no slots", "{ \"commands\": [] }", "no key \"slots\""),
                ("no commands", "{ \"slots\": [] }", "no key \"commands\""),
                ("slots not an array", "{ \"slots\": {}, \"commands\": [] }", "key \"slots\" is not an array"),
                ("an unknown top-level key", "{ \"slots\": [], \"commands\": [], \"sets\": [] }", "unknown key \"sets\""),
                ("a key given twice", "{ \"slots\": [], \"slots\": [], \"commands\": [] }", "key \"slots\" given twice"),
                ("a slot not an object", "{ \"slots\": [\"ship\"], \"commands\": [] }", "slots[0]: not a JSON object"),
                ("an unknown slot key", "{ \"slots\": [{ \"slotName\": \"ship\", \"slotType\": \"Enumerated\", \"kind\": 1 }], \"commands\": [] }", "slots[0] (\"ship\"): unknown key \"kind\""),
                ("no slotName", "{ \"slots\": [{ \"slotType\": \"Enumerated\" }], \"commands\": [] }", "slots[0]: no key \"slotName\""),
                ("no slotType", "{ \"slots\": [{ \"slotName\": \"ship\" }], \"commands\": [] }", "slots[0] (\"ship\"): no key \"slotType\""),
                ("a slotName not a string", "{ \"slots\": [{ \"slotName\": 1, \"slotType\": \"Enumerated\" }], \"commands\": [] }", "slots[0]: key \"slotName\" is not a string"),
                ("an empty slotName", "{ \"slots\": [{ \"slotName\": \"\", \"slotType\": \"Enumerated\" }], \"commands\": [] }", "slots[0] (\"\"): slotName is empty"),
                ("a duplicate slotName", "{ \"slots\": [" + Ship + ", " + Ship + "], \"commands\": [] }", "slots[1] (\"ship\"): slotName also names slots[0]"),
                ("an unknown slotType", "{ \"slots\": [{ \"slotName\": \"ship\", \"slotType\": \"Number\" }], \"commands\": [] }", "slots[0] (\"ship\"): slotType \"Number\" is not Enumerated or NumberSequence"),
                ("values not an array of strings", "{ \"slots\": [{ \"slotName\": \"ship\", \"slotType\": \"Enumerated\", \"values\": [1] }], \"commands\": [] }", "slots[0] (\"ship\"): key \"values\" is not an array of strings"),
                ("an alias without canonical", "{ \"slots\": [{ \"slotName\": \"ship\", \"slotType\": \"Enumerated\", \"aliases\": [{ \"variant\": \"b\" }] }], \"commands\": [] }", "slots[0] (\"ship\"): aliases[0]: no key \"canonical\""),
                ("minWords not an integer", "{ \"slots\": [{ \"slotName\": \"range\", \"slotType\": \"NumberSequence\", \"minWords\": 1.5 }], \"commands\": [] }", "slots[0] (\"range\"): key \"minWords\" is not an integer"),
                ("a NumberSequence with minWords 0", "{ \"slots\": [{ \"slotName\": \"range\", \"slotType\": \"NumberSequence\", \"minWords\": 0 }], \"commands\": [] }", "slots[0] (\"range\"): minWords 0 is below 1"),
                ("a NumberSequence with maxWords below minWords", "{ \"slots\": [{ \"slotName\": \"range\", \"slotType\": \"NumberSequence\", \"minWords\": 2, \"maxWords\": 1 }], \"commands\": [] }", "slots[0] (\"range\"): maxWords 1 is below minWords 2"),
                ("a command not an object", "{ \"slots\": [], \"commands\": [[]] }", "commands[0]: not a JSON object"),
                ("an unknown command key", "{ \"slots\": [], \"commands\": [{ \"intent\": \"stop\", \"patterns\": [\"stop\"], \"set\": \"common\" }] }", "commands[0] (\"stop\"): unknown key \"set\""),
                ("no intent", "{ \"slots\": [], \"commands\": [{ \"patterns\": [\"stop\"] }] }", "commands[0]: no key \"intent\""),
                ("an empty intent", "{ \"slots\": [], \"commands\": [{ \"intent\": \"\", \"patterns\": [\"stop\"] }] }", "commands[0] (\"\"): intent is empty"),
                ("no patterns key", "{ \"slots\": [], \"commands\": [{ \"intent\": \"stop\" }] }", "commands[0] (\"stop\"): no key \"patterns\""),
                ("a command with no patterns", "{ \"slots\": [], \"commands\": [{ \"intent\": \"stop\", \"patterns\": [] }] }", "commands[0] (\"stop\"): no patterns"),
                ("an empty pattern", "{ \"slots\": [], \"commands\": [{ \"intent\": \"stop\", \"patterns\": [\"stop\"] }, { \"intent\": \"go\", \"patterns\": [\"go\", \"  \"] }] }", "commands[1] (\"go\"): patterns[1] \"  \": empty"),
                ("allowPartialMatch not a boolean", "{ \"slots\": [], \"commands\": [{ \"intent\": \"stop\", \"patterns\": [\"stop\"], \"allowPartialMatch\": \"yes\" }] }", "commands[0] (\"stop\"): key \"allowPartialMatch\" is not a boolean"),
                ("a pattern naming an undeclared slot", "{ \"slots\": [" + Ship + "], \"commands\": [{ \"intent\": \"fire\", \"patterns\": [\"fire at {ship}\", \"fire at {target}\"] }] }", "commands[0] (\"fire\"): patterns[1] \"fire at {target}\": {target} names no declared slot"),
                ("a pattern naming an undeclared optional slot", "{ \"slots\": [" + Ship + "], \"commands\": [{ \"intent\": \"fire\", \"patterns\": [\"fire {?count} at {ship}\"] }] }", "commands[0] (\"fire\"): patterns[0] \"fire {?count} at {ship}\": {?count} names no declared slot"),
            };
            foreach (var (what, json, want) in refusals)
                Expect("refuses " + what, Parsed(json), "stop 2: grammar file t.json: " + want);
            Expect(
                "refuses a missing file",
                Caught(() => Describe(Load("no-such-grammar.json"))),
                "stop 2: grammar file no-such-grammar.json: no such file"
            );

            // Read from the working directory: the stage, where stage.sh puts demo-grammar.json
            // and from where `dotnet run` runs the rig.
            var demo = (Program.DemoSlots(), Program.DemoCommands());
            Expect(
                "demo-grammar.json is the compiled demo grammar, field by field",
                Caught(() => Describe(Load("demo-grammar.json"))),
                Describe(demo)
            );
            Expect(
                "demo-grammar.json's GenerateGrammarJson is the compiled demo grammar's",
                Caught(() => Printed(Load("demo-grammar.json"))),
                Printed(demo)
            );
            return failed == 0 ? 0 : 1;
        }
    }
}
