namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Where header and footer text sits on a page.
    /// </summary>
    public enum PagePosition
    {
        /// <summary>Top margin, left-aligned.</summary>
        TopLeft,
        /// <summary>Top margin, centered.</summary>
        TopCenter,
        /// <summary>Top margin, right-aligned.</summary>
        TopRight,
        /// <summary>Bottom margin, left-aligned.</summary>
        BottomLeft,
        /// <summary>Bottom margin, centered.</summary>
        BottomCenter,
        /// <summary>Bottom margin, right-aligned.</summary>
        BottomRight,
    }
}
