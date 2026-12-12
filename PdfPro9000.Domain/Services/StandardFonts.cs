namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Picks the standard PDF font (every reader has these) closest to a font that can't be used, by its style.
    /// </summary>
    public static class StandardFonts
    {
        /// <summary>The Courier, Times or Helvetica variant matching the style. Fixed pitch wins over serif.</summary>
        public static string Closest(bool serif, bool fixedPitch, bool bold, bool italic)
        {
            if (fixedPitch)
            {
                return (bold, italic) switch
                {
                    (true, true) => "Courier-BoldOblique",
                    (true, false) => "Courier-Bold",
                    (false, true) => "Courier-Oblique",
                    _ => "Courier",
                };
            }

            if (serif)
            {
                return (bold, italic) switch
                {
                    (true, true) => "Times-BoldItalic",
                    (true, false) => "Times-Bold",
                    (false, true) => "Times-Italic",
                    _ => "Times-Roman",
                };
            }

            return (bold, italic) switch
            {
                (true, true) => "Helvetica-BoldOblique",
                (true, false) => "Helvetica-Bold",
                (false, true) => "Helvetica-Oblique",
                _ => "Helvetica",
            };
        }

        /// <summary>Guesses style from a font's name, for fonts whose descriptor flags say nothing, like "ABCDEF+Arial-BoldMT".</summary>
        public static (bool Bold, bool Italic, bool Serif, bool FixedPitch) FromName(string name)
        {
            var n = (name ?? string.Empty).ToLowerInvariant();
            var plus = n.IndexOf('+', StringComparison.Ordinal);
            if (plus is > 0 and <= 7)
            {
                n = n[(plus + 1)..];
            }

            var bold = n.Contains("bold", StringComparison.Ordinal) || n.Contains("black", StringComparison.Ordinal) || n.Contains("heavy", StringComparison.Ordinal) || n.Contains("semibold", StringComparison.Ordinal);
            var italic = n.Contains("italic", StringComparison.Ordinal) || n.Contains("oblique", StringComparison.Ordinal);
            var fixedPitch = n.Contains("courier", StringComparison.Ordinal) || n.Contains("mono", StringComparison.Ordinal) || n.Contains("consolas", StringComparison.Ordinal);
            var serif = n.Contains("times", StringComparison.Ordinal) || n.Contains("serif", StringComparison.Ordinal) && !n.Contains("sans", StringComparison.Ordinal)
                || n.Contains("georgia", StringComparison.Ordinal) || n.Contains("garamond", StringComparison.Ordinal) || n.Contains("cambria", StringComparison.Ordinal)
                || n.Contains("book", StringComparison.Ordinal) || n.Contains("minion", StringComparison.Ordinal) || n.Contains("palatino", StringComparison.Ordinal);
            return (bold, italic, serif, fixedPitch);
        }
    }
}
