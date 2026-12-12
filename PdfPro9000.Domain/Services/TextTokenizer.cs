using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>Splits page text into words for comparing documents.</summary>
    public static class TextTokenizer
    {
        /// <summary>The words on the page in reading order, split at whitespace, with their character ranges.</summary>
        public static IReadOnlyList<TextToken> Words(PageText text)
        {
            ArgumentNullException.ThrowIfNull(text);
            var tokens = new List<TextToken>();
            var start = -1;
            var value = text.Text;
            for (var i = 0; i <= value.Length; i++)
            {
                // Soft hyphens and zero-width characters PDFium reports at line ends are not part of any word.
                var inWord = i < value.Length && !char.IsWhiteSpace(value[i]) && value[i] is not ('­' or '​' or '￾' or '\u0002');
                if (inWord && start < 0)
                {
                    start = i;
                }
                else if (!inWord && start >= 0)
                {
                    tokens.Add(new TextToken(text.PageIndex, start, i, value[start..i]));
                    start = -1;
                }
            }

            return tokens;
        }
    }
}
