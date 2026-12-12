using System.Text;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Character widths of the standard Helvetica font (Adobe's AFM, in thousandths of the font size), used to wrap
    /// text written into comment appearances with the non-embedded Helvetica font.
    /// </summary>
    public static class HelveticaMetrics
    {
        // ASCII 32 to 126.
        private static readonly short[] Ascii =
        {
            278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
            556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
            1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
            667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
            333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
            556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584,
        };

        private const int Fallback = 556;

        /// <summary>The width of <paramref name="c"/> in thousandths of the font size.</summary>
        public static int Width(char c)
        {
            if (c >= 32 && c <= 126)
            {
                return Ascii[c - 32];
            }

            // Accented letters are as wide as their base letter (é as e, Ä as A).
            var decomposed = c.ToString().Normalize(NormalizationForm.FormD);
            if (decomposed.Length > 1 && decomposed[0] >= 32 && decomposed[0] <= 126)
            {
                return Ascii[decomposed[0] - 32];
            }

            return c switch
            {
                ' ' => 278,
                '–' => 556,
                '—' => 1000,
                '‘' or '’' or '‚' => 222,
                '“' or '”' or '„' => 333,
                '•' => 350,
                '…' => 1000,
                '€' => 556,
                'Æ' => 1000,
                'æ' => 889,
                'Œ' => 1000,
                'œ' => 944,
                'ß' => 611,
                _ => Fallback,
            };
        }

        /// <summary>The width of <paramref name="text"/> in points at <paramref name="fontSize"/>.</summary>
        public static double Measure(string text, double fontSize)
        {
            ArgumentNullException.ThrowIfNull(text);
            var total = 0;
            foreach (var c in text)
            {
                total += Width(c);
            }

            return total * fontSize / 1000;
        }
    }
}
