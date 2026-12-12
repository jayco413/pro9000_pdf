namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How pages are laid out in the document view.
    /// </summary>
    public enum PageViewMode
    {
        /// <summary>One column of pages, scrolling continuously.</summary>
        SingleContinuous,

        /// <summary>Two pages side by side, scrolling continuously.</summary>
        TwoPageContinuous,
    }
}
