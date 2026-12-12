using System.Globalization;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Parses PDF date strings (<c>D:YYYYMMDDHHmmSSOHH'mm'</c>), where everything after the year is optional.
    /// </summary>
    public static class PdfDateParser
    {
        /// <summary>Parses a PDF date; missing parts default to the start of the period and a missing offset to UTC.</summary>
        /// <returns>The date, or null when there is no four-digit year or the date doesn't exist.</returns>
        public static DateTimeOffset? Parse(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var s = text.Trim();
            if (s.StartsWith("D:", StringComparison.Ordinal))
            {
                s = s[2..];
            }

            var digits = new string(s.TakeWhile(char.IsDigit).ToArray());
            if (digits.Length < 4)
            {
                return null;
            }

            int Part(int start, int length, int fallback) =>
                digits.Length >= start + length && int.TryParse(digits.AsSpan(start, length), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : fallback;

            var year = Part(0, 4, 1);
            var month = Math.Clamp(Part(4, 2, 1), 1, 12);
            var day = Math.Clamp(Part(6, 2, 1), 1, DateTime.DaysInMonth(year, month));
            var hour = Math.Clamp(Part(8, 2, 0), 0, 23);
            var minute = Math.Clamp(Part(10, 2, 0), 0, 59);
            var second = Math.Clamp(Part(12, 2, 0), 0, 59);
            var offset = ParseOffset(s[digits.Length..]);
            try
            {
                return new DateTimeOffset(year, month, day, hour, minute, second, offset);
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        /// <summary>
        /// Formats a date the way PDF expects it, for writing document information.
        /// </summary>
        public static string Format(DateTimeOffset date)
        {
            var sign = date.Offset < TimeSpan.Zero ? '-' : '+';
            var offset = date.Offset.Duration();
            return string.Create(CultureInfo.InvariantCulture, $"D:{date:yyyyMMddHHmmss}{sign}{offset.Hours:00}'{offset.Minutes:00}'");
        }

        private static TimeSpan ParseOffset(string rest)
        {
            if (rest.Length == 0 || rest[0] == 'Z' || (rest[0] != '+' && rest[0] != '-'))
            {
                return TimeSpan.Zero;
            }

            var sign = rest[0] == '-' ? -1 : 1;
            var digits = new string(rest[1..].Where(char.IsDigit).ToArray());
            var hours = digits.Length >= 2 ? int.Parse(digits[..2], CultureInfo.InvariantCulture) : 0;
            var minutes = digits.Length >= 4 ? int.Parse(digits.Substring(2, 2), CultureInfo.InvariantCulture) : 0;
            if (hours > 14 || minutes > 59)
            {
                return TimeSpan.Zero;
            }

            return TimeSpan.FromMinutes(sign * ((hours * 60) + minutes));
        }
    }
}
