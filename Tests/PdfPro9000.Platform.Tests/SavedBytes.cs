using System.IO.Compression;
using System.Text;

namespace PdfPro9000.Platform.Tests
{
    /// <summary>
    /// Looks through every stream in a saved file, including objects nothing refers to any more and earlier revisions,
    /// the way someone recovering redacted content would.
    /// </summary>
    internal static class SavedBytes
    {
        /// <summary>The raw file and every stream decompressed, as Latin-1 text.</summary>
        public static string Everything(byte[] file)
        {
            var text = new StringBuilder(Encoding.Latin1.GetString(file));
            var raw = Encoding.Latin1.GetString(file);
            var at = 0;
            while ((at = raw.IndexOf("stream", at, StringComparison.Ordinal)) >= 0)
            {
                var start = at + "stream".Length;
                if (start < raw.Length && raw[start] == '\r')
                {
                    start++;
                }

                if (start < raw.Length && raw[start] == '\n')
                {
                    start++;
                }

                var end = raw.IndexOf("endstream", start, StringComparison.Ordinal);
                if (end < 0)
                {
                    break;
                }

                text.Append('\n').Append(Inflate(file.AsSpan(start, end - start).ToArray()));
                at = end + "endstream".Length;
            }

            return text.ToString();
        }

        /// <summary>True when the text appears anywhere, literally or as a hex string.</summary>
        public static bool Contains(byte[] file, string text)
        {
            var all = Everything(file);
            var hex = Convert.ToHexString(Encoding.Latin1.GetBytes(text));
            return all.Contains(text, StringComparison.Ordinal) || all.Contains(hex, StringComparison.OrdinalIgnoreCase);
        }

        private static string Inflate(byte[] data)
        {
            try
            {
                using var input = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
                using var output = new MemoryStream();
                input.CopyTo(output);
                return Encoding.Latin1.GetString(output.ToArray());
            }
            catch (Exception ex) when (ex is InvalidDataException || ex.GetType().Name == "ZLibException")
            {
                return string.Empty;
            }
        }
    }
}
