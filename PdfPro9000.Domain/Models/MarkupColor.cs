using System.Globalization;

namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// An sRGB color with alpha, used for markup, ink, shapes and text added to pages.
    /// </summary>
    public readonly record struct MarkupColor(byte R, byte G, byte B, byte A = 255)
    {
        /// <summary>The default highlight yellow.</summary>
        public static MarkupColor Yellow { get; } = new(255, 235, 59);

        /// <summary>The default shape red.</summary>
        public static MarkupColor Red { get; } = new(229, 57, 53);

        /// <summary>The default ink blue.</summary>
        public static MarkupColor Blue { get; } = new(30, 136, 229);

        /// <summary>Opaque black.</summary>
        public static MarkupColor Black { get; } = new(0, 0, 0);

        /// <summary>Formats as <c>#RRGGBB</c>, or <c>#AARRGGBB</c> when not fully opaque.</summary>
        public string ToHex() => A == 255 ? $"#{R:X2}{G:X2}{B:X2}" : $"#{A:X2}{R:X2}{G:X2}{B:X2}";

        /// <summary>Parses <c>#RGB</c>, <c>#RRGGBB</c> or <c>#AARRGGBB</c> (the leading # is optional).</summary>
        public static bool TryParse(string? text, out MarkupColor color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var hex = text.Trim().TrimStart('#');
            if (hex.Length == 3)
            {
                hex = string.Concat(hex.Select(c => new string(c, 2)));
            }

            if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            var alpha = hex.Length == 8 ? (byte)(value >> 24) : (byte)255;
            color = new MarkupColor((byte)(value >> 16), (byte)(value >> 8), (byte)value, alpha);
            return true;
        }
    }
}
