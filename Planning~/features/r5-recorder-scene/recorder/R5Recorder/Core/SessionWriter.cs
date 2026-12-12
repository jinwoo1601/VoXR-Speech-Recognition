// ============================================================================
// Purpose:  Writes one session folder as the store's contract sets it: the log's
//           header, then per take its WAV (never overwritten), its sha256.txt line
//           and its log record, in that order, each flushed
// Layer:    R5Recorder.Core
// Owns:     SessionWriter (class)
// Depends:  Digest
// ============================================================================
using System;
using System.Globalization;
using System.IO;

namespace R5Recorder
{
    public sealed class SessionWriter
    {
        public const string LogFile = "log.jsonl";
        public const string ShaFile = "sha256.txt";

        public readonly string Folder;

        SessionWriter(string folder) => Folder = folder;

        // Refuses a folder that already exists, so a session is never written over.
        public static bool TryCreate(string folder, string headerLine, out SessionWriter writer, out string refusal)
        {
            writer = null;
            if (Directory.Exists(folder) || File.Exists(folder))
            {
                refusal = $"{Path.GetFileName(folder)} already exists here; raise the session number";
                return false;
            }
            Directory.CreateDirectory(folder);
            writer = new SessionWriter(folder);
            writer.Append(LogFile, headerLine + "\n");
            writer.Append(ShaFile, "");
            refusal = null;
            return true;
        }

        // The next session number free under sessionsRoot for that speaker and
        // condition: one past the highest there.
        public static int NextNumber(string sessionsRoot, string speaker, string condition)
        {
            string prefix = speaker + "-" + condition + "-";
            int highest = 0;
            if (Directory.Exists(sessionsRoot))
                foreach (string dir in Directory.GetDirectories(sessionsRoot))
                {
                    string name = Path.GetFileName(dir);
                    if (name.StartsWith(prefix, StringComparison.Ordinal)
                        && int.TryParse(name.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture,
                            out int n))
                        highest = Math.Max(highest, n);
                }
            return highest + 1;
        }

        public void WriteTake(string file, byte[] wav, string recordLine)
        {
            using (var stream = new FileStream(Path.Combine(Folder, file), FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(wav, 0, wav.Length);
                stream.Flush(true);
            }
            Append(ShaFile, Digest.Sha256Hex(wav) + "  " + file + "\n");
            Append(LogFile, recordLine + "\n");
        }

        void Append(string file, string text)
        {
            byte[] bytes = Digest.Utf8.GetBytes(text);
            using (var stream = new FileStream(Path.Combine(Folder, file), FileMode.Append, FileAccess.Write))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }
    }
}
