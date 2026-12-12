namespace PdfPro9000.ShellExtension
{
    /// <summary>A rendered first page: top-down BGRX pixels with 4 bytes per pixel and no row padding.</summary>
    internal sealed record ThumbnailImage(byte[] Pixels, int Width, int Height);
}
