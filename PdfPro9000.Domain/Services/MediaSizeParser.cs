using System.Globalization;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Reads a printer's paper size from CUPS options (<c>lpoptions -p</c> output), such as <c>media=iso_a4_210x297mm</c>,
    /// <c>media=na_letter_8.5x11in</c>, <c>media=A4</c> or <c>PageSize=Letter</c>.
    /// </summary>
    public static class MediaSizeParser
    {
        private static readonly Dictionary<string, (double Width, double Height)> Named = new(StringComparer.OrdinalIgnoreCase)
        {
            ["letter"] = (612, 792),
            ["legal"] = (612, 1008),
            ["tabloid"] = (792, 1224),
            ["ledger"] = (792, 1224),
            ["executive"] = (522, 756),
            ["a3"] = (842, 1191),
            ["a4"] = (595, 842),
            ["a5"] = (420, 595),
            ["b5"] = (499, 709),
        };

        /// <summary>
        /// Finds the paper size, in points with the shorter side first. False when the options name no size this
        /// recognizes.
        /// </summary>
        public static bool TryParse(string? options, out double width, out double height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrWhiteSpace(options))
            {
                return false;
            }

            foreach (var token in options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var separator = token.IndexOf('=', StringComparison.Ordinal);
                if (separator <= 0)
                {
                    continue;
                }

                var key = token[..separator];
                if (!key.Equals("media", StringComparison.OrdinalIgnoreCase) && !key.Equals("PageSize", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // media can list the size with a source or type ("A4,tray-1"); the size comes first.
                var value = token[(separator + 1)..].Split(',')[0].Trim('\'', '"');
                if (TryParseValue(value, out width, out height))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryParseValue(string value, out double width, out double height)
        {
            width = 0;
            height = 0;

            // PWG self-describing names end in "_<width>x<height>mm" or "_<width>x<height>in".
            var last = value.LastIndexOf('_');
            var dimensions = last >= 0 ? value[(last + 1)..] : value;
            var unit = dimensions.EndsWith("mm", StringComparison.OrdinalIgnoreCase) ? 72 / 25.4
                : dimensions.EndsWith("in", StringComparison.OrdinalIgnoreCase) ? 72.0
                : 0;
            if (unit > 0)
            {
                var parts = dimensions[..^2].Split('x');
                if (parts.Length == 2
                    && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var first)
                    && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var second)
                    && first > 0 && second > 0)
                {
                    width = Math.Round(Math.Min(first, second) * unit, 2);
                    height = Math.Round(Math.Max(first, second) * unit, 2);
                    return true;
                }
            }

            var name = value.StartsWith("na_", StringComparison.OrdinalIgnoreCase) || value.StartsWith("iso_", StringComparison.OrdinalIgnoreCase)
                ? value.Split('_')[1]
                : value;
            if (Named.TryGetValue(name, out var size))
            {
                (width, height) = size;
                return true;
            }

            return false;
        }
    }
}
