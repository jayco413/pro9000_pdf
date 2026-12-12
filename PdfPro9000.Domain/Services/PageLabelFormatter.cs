using System.Globalization;
using System.Text;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Writes page labels the way the PDF specification numbers them (ISO 32000, 12.4.2).
    /// </summary>
    public static class PageLabelFormatter
    {
        private static readonly (int Value, string Numeral)[] Romans =
        {
            (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"),
            (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I"),
        };

        /// <summary>
        /// The label of page <paramref name="pageIndex"/>, or its plain page number when no range covers it.
        /// </summary>
        public static string Format(IReadOnlyList<PageLabelRange> ranges, int pageIndex)
        {
            ArgumentNullException.ThrowIfNull(ranges);
            var range = RangeFor(ranges, pageIndex);
            if (range is null)
            {
                return (pageIndex + 1).ToString(CultureInfo.CurrentCulture);
            }

            var number = range.FirstNumber + (pageIndex - range.StartPage);
            return range.Prefix + FormatNumber(range.Style, number);
        }

        /// <summary>The range that covers <paramref name="pageIndex"/>: the last one starting at or before it.</summary>
        public static PageLabelRange? RangeFor(IReadOnlyList<PageLabelRange> ranges, int pageIndex)
        {
            ArgumentNullException.ThrowIfNull(ranges);
            PageLabelRange? found = null;
            foreach (var range in ranges)
            {
                if (range.StartPage <= pageIndex && (found is null || range.StartPage >= found.StartPage))
                {
                    found = range;
                }
            }

            return found;
        }

        /// <summary>Writes <paramref name="number"/> in a label style: digits, Roman numerals or letters; empty for a style with no number.</summary>
        public static string FormatNumber(PageLabelStyle style, int number) => style switch
        {
            PageLabelStyle.Decimal => number.ToString(CultureInfo.InvariantCulture),
            PageLabelStyle.UpperRoman => ToRoman(number),
            PageLabelStyle.LowerRoman => ToRoman(number).ToLowerInvariant(),
            PageLabelStyle.UpperLetters => ToLetters(number),
            PageLabelStyle.LowerLetters => ToLetters(number).ToLowerInvariant(),
            _ => string.Empty,
        };

        /// <summary>Roman numerals; numbers below 1 have none, so they are written in digits.</summary>
        public static string ToRoman(int number)
        {
            if (number < 1)
            {
                return number.ToString(CultureInfo.InvariantCulture);
            }

            var text = new StringBuilder();
            var rest = number;
            foreach (var (value, numeral) in Romans)
            {
                while (rest >= value)
                {
                    text.Append(numeral);
                    rest -= value;
                }
            }

            return text.ToString();
        }

        /// <summary>A to Z for 1 to 26, AA to ZZ for 27 to 52, and so on (the letter repeats; it is not base 26).</summary>
        public static string ToLetters(int number)
        {
            if (number < 1)
            {
                return number.ToString(CultureInfo.InvariantCulture);
            }

            var letter = (char)('A' + ((number - 1) % 26));
            return new string(letter, ((number - 1) / 26) + 1);
        }
    }
}
