namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// An image to place in a PDF, with its resolution, which sets its printed size.
    /// </summary>
    /// <param name="Image">BGRA pixels.</param>
    /// <param name="DpiX">Horizontal resolution.</param>
    /// <param name="DpiY">Vertical resolution.</param>
    public sealed record PageImage(RenderedPage Image, double DpiX, double DpiY);
}
