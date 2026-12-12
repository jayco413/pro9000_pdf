namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A run of characters on one page: <see cref="Start"/> inclusive, <see cref="End"/> exclusive.
    /// </summary>
    public readonly record struct TextRange(int PageIndex, int Start, int End)
    {
        /// <summary>Number of characters in the range.</summary>
        public int Length => End - Start;

        /// <summary>True when the range holds no characters.</summary>
        public bool IsEmpty => End <= Start;
    }
}
