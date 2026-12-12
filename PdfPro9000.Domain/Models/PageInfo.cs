namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The geometry of one page: its crop box in page space (before rotation) and its /Rotate value.
    /// </summary>
    /// <param name="Index">Zero-based page index.</param>
    /// <param name="Left">Crop box left edge in points.</param>
    /// <param name="Bottom">Crop box bottom edge in points.</param>
    /// <param name="Width">Crop box width in points, before rotation.</param>
    /// <param name="Height">Crop box height in points, before rotation.</param>
    /// <param name="Rotation">Clockwise quarter turns applied when the page is displayed (0 to 3).</param>
    public sealed record PageInfo(int Index, double Left, double Bottom, double Width, double Height, int Rotation)
    {
        /// <summary>Whether the page is shown sideways (90 or 270 degrees), which swaps its displayed width and height.</summary>
        public bool IsSideways => Rotation % 2 == 1;

        /// <summary>Displayed width in points, after rotation.</summary>
        public double DisplayWidth => IsSideways ? Height : Width;

        /// <summary>Displayed height in points, after rotation.</summary>
        public double DisplayHeight => IsSideways ? Width : Height;
    }
}
