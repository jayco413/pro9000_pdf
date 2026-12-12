namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// What a file manager asked the Linux thumbnailer for: a PNG of page 1, its longer side <paramref name="Size"/>
    /// pixels, written to <paramref name="OutputPath"/>.
    /// </summary>
    public sealed record ThumbnailRequest(int Size, string InputPath, string OutputPath);
}
