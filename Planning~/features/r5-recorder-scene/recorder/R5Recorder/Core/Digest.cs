// ============================================================================
// Purpose:  SHA-256 as lowercase hex, and the strict UTF-8 without a byte-order
//           mark that every store file is written and read in
// Layer:    R5Recorder.Core
// Owns:     Digest (static class)
// Depends:  (none)
// ============================================================================
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace R5Recorder
{
    public static class Digest
    {
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static string Sha256Hex(byte[] data)
        {
            byte[] hash;
            using (var sha = SHA256.Create())
                hash = sha.ComputeHash(data);
            var sb = new StringBuilder(64);
            foreach (byte b in hash)
                sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static string Sha256Hex(string text) => Sha256Hex(Utf8.GetBytes(text));
    }
}
