namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Which way a line of text runs in page space while grouping characters into lines.
    /// </summary>
    public enum LineDirection
    {
        /// <summary>Not yet known: the line has one character, or none.</summary>
        Unknown,
        /// <summary>Characters run left to right along the x axis.</summary>
        Horizontal,
        /// <summary>Characters run along the y axis, as in rotated or vertical text.</summary>
        Vertical,
    }
}
