namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How to lay pages out on paper and how the printer should print them.
    /// </summary>
    /// <param name="Scaling">Page sizing when one page prints per sheet. Several pages per sheet and booklets always fit.</param>
    /// <param name="CustomPercent">The scale for <see cref="PrintScaling.Custom"/>, from 1 to 1000.</param>
    /// <param name="PagesPerSheet">1, 2, 4, 6, 9 or 16 pages on each side of a sheet. Ignored for booklets.</param>
    /// <param name="Booklet">Fold-in-half booklet: two pages per side, ordered so the folded sheets read in order.</param>
    /// <param name="Duplex">One or two sided. Booklets need <see cref="DuplexMode.ShortEdge"/>.</param>
    /// <param name="Grayscale">Print in shades of gray.</param>
    public sealed record PrintOptions(
        PrintScaling Scaling = PrintScaling.Fit,
        int CustomPercent = 100,
        int PagesPerSheet = 1,
        bool Booklet = false,
        DuplexMode Duplex = DuplexMode.OneSided,
        bool Grayscale = false)
    {
        /// <summary>The page counts per sheet the print dialog offers.</summary>
        public static IReadOnlyList<int> SupportedPagesPerSheet { get; } = new[] { 1, 2, 4, 6, 9, 16 };

        /// <summary>Lowest custom scale, in percent.</summary>
        public const int MinPercent = 1;

        /// <summary>Highest custom scale, in percent.</summary>
        public const int MaxPercent = 1000;

        /// <summary>The default: each page fitted to one side of a sheet, in color, one sided.</summary>
        public static PrintOptions Default { get; } = new();

        /// <summary>
        /// Whether every page simply fills its own sheet, which a printer system that fits pages to paper (CUPS) can
        /// print from the document as it is, without laying pages out first.
        /// </summary>
        public bool IsOnePageFitted => !Booklet && PagesPerSheet == 1 && Scaling == PrintScaling.Fit;
    }
}
