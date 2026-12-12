using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// A box as displayed: its top-left corner in page space, the page-space directions of right and up on screen,
    /// and its displayed size in points.
    /// </summary>
    internal sealed record DisplayBox(PdfPoint Origin, PdfPoint Right, PdfPoint Up, double Width, double Height)
    {
        /// <summary>Maps a point measured from the displayed top-left corner (y down) to page space.</summary>
        public PdfPoint ToPage(double x, double y) => new(Origin.X + (Right.X * x) - (Up.X * y), Origin.Y + (Right.Y * x) - (Up.Y * y));
    }
}
