namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// A rendered page or part of a page: 32-bit BGRA pixels, premultiplied, top row first.
    /// </summary>
    /// <param name="Pixels">Pixel data, <paramref name="Stride"/> bytes per row.</param>
    /// <param name="Width">Width in pixels.</param>
    /// <param name="Height">Height in pixels.</param>
    /// <param name="Stride">Bytes per row.</param>
    public sealed record RenderedPage(byte[] Pixels, int Width, int Height, int Stride);
}
