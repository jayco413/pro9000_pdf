namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Decides whether text can be written with the PDF standard fonts (WinAnsiEncoding), which need no embedding.
    /// Other text needs an embedded Unicode font, which makes the file much larger.
    /// </summary>
    public static class WinAnsiText
    {
        // Windows-1252 characters in 0x80-0x9F, which WinAnsiEncoding maps to these Unicode code points.
        private const string Extras = "\u20AC\u201A\u0192\u201E\u2026\u2020\u2021\u02C6\u2030\u0160\u2039\u0152\u017D\u2018\u2019\u201C\u201D\u2022\u2013\u2014\u02DC\u2122\u0161\u203A\u0153\u017E\u0178";

        // The 0x80-0x9F codes that Extras' characters use, in the same order.
        private static readonly byte[] ExtraCodes =
        {
            0x80, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C, 0x8E, 0x91,
            0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9A, 0x9B, 0x9C, 0x9E, 0x9F,
        };

        /// <summary>The WinAnsiEncoding code of <paramref name="c"/>; false when the encoding has no such character.</summary>
        public static bool TryGetCode(char c, out byte code)
        {
            if ((c >= 0x20 && c < 0x7F) || (c >= 0xA0 && c <= 0xFF))
            {
                code = (byte)c;
                return true;
            }

            var extra = Extras.IndexOf(c, StringComparison.Ordinal);
            code = extra >= 0 ? ExtraCodes[extra] : (byte)0;
            return extra >= 0;
        }

        /// <summary>True when every character of <paramref name="text"/> is in WinAnsiEncoding, so the standard fonts can write it.</summary>
        public static bool CanEncode(string text)
        {
            foreach (var c in text)
            {
                var ok = (c >= 0x20 && c < 0x7F) || (c >= 0xA0 && c <= 0xFF) || Extras.Contains(c);
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
