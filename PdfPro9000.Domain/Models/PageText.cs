namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The text layer of one page, in reading order.
    /// </summary>
    public sealed class PageText
    {
        /// <summary>Builds the text layer of a page from its characters, in reading order.</summary>
        /// <param name="pageIndex">The zero-based page index.</param>
        /// <param name="chars">The page's characters, in reading order.</param>
        public PageText(int pageIndex, IReadOnlyList<TextChar> chars)
        {
            PageIndex = pageIndex;
            Chars = chars;
            Text = new string(chars.Select(c => c.Value).ToArray());
        }

        /// <summary>The zero-based page index.</summary>
        public int PageIndex { get; }

        /// <summary>The page's characters, in reading order, with their boxes.</summary>
        public IReadOnlyList<TextChar> Chars { get; }

        /// <summary>The characters as one string; index <c>i</c> is <c>Chars[i]</c>.</summary>
        public string Text { get; }

        /// <summary>The text layer of a page that has no text.</summary>
        public static PageText Empty(int pageIndex) => new(pageIndex, Array.Empty<TextChar>());
    }
}
