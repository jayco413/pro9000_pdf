namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How a page is sized on the sheet when one page prints per sheet.
    /// </summary>
    public enum PrintScaling
    {
        /// <summary>Enlarge or shrink each page to fill the printable area.</summary>
        Fit,

        /// <summary>Print at 100%, centered on the paper; anything past the paper's edge is cut off.</summary>
        ActualSize,

        /// <summary>Print at 100%, shrinking only pages that don't fit the printable area.</summary>
        ShrinkOversized,

        /// <summary>Print at the percentage in <see cref="PrintOptions.CustomPercent"/>, centered on the paper.</summary>
        Custom,
    }
}
