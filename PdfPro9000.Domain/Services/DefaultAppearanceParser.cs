using System.Globalization;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Reads the font size and text color from a default appearance string (/DA), such as
    /// <c>/Helv 12 Tf 0 0 1 rg</c>. Gray (<c>g</c>) and CMYK (<c>k</c>) colors are converted to RGB.
    /// </summary>
    public static class DefaultAppearanceParser
    {
        /// <summary>Reads the last font size and color set in <paramref name="appearance"/>.</summary>
        /// <returns>True when a positive font size was found; <paramref name="color"/> is black when the string sets none.</returns>
        public static bool TryParse(string? appearance, out double fontSize, out MarkupColor color)
        {
            fontSize = 0;
            color = MarkupColor.Black;
            if (string.IsNullOrWhiteSpace(appearance))
            {
                return false;
            }

            var tokens = appearance.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < tokens.Length; i++)
            {
                switch (tokens[i])
                {
                    case "Tf" when i >= 1 && Number(tokens[i - 1], out var size):
                        fontSize = size;
                        break;
                    case "g" when i >= 1 && Number(tokens[i - 1], out var gray):
                        color = Rgb(gray, gray, gray);
                        break;
                    case "rg" when i >= 3 && Number(tokens[i - 3], out var r) && Number(tokens[i - 2], out var g) && Number(tokens[i - 1], out var b):
                        color = Rgb(r, g, b);
                        break;
                    case "k" when i >= 4 && Number(tokens[i - 4], out var c) && Number(tokens[i - 3], out var m) && Number(tokens[i - 2], out var y) && Number(tokens[i - 1], out var black):
                        color = Rgb((1 - c) * (1 - black), (1 - m) * (1 - black), (1 - y) * (1 - black));
                        break;
                }
            }

            return fontSize > 0;
        }

        private static bool Number(string token, out double value) =>
            double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static MarkupColor Rgb(double r, double g, double b) =>
            new(Channel(r), Channel(g), Channel(b));

        private static byte Channel(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }
}
