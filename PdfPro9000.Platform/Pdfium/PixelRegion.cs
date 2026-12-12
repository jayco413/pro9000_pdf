namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// The part of a page to render, in pixels of the full page at the requested scale.
    /// </summary>
    public readonly record struct PixelRegion(int X, int Y, int Width, int Height);
}
