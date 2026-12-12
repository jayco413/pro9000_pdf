using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>Compares words by their text only, wherever they are on their pages.</summary>
    public sealed class WordComparer : IEqualityComparer<TextToken>
    {
        /// <summary>The shared instance.</summary>
        public static WordComparer Instance { get; } = new();

        /// <summary>True when both words have the same text, case-sensitively.</summary>
        public bool Equals(TextToken x, TextToken y) => string.Equals(x.Text, y.Text, StringComparison.Ordinal);

        /// <summary>A hash of the word's text.</summary>
        public int GetHashCode(TextToken obj) => StringComparer.Ordinal.GetHashCode(obj.Text ?? string.Empty);
    }
}
