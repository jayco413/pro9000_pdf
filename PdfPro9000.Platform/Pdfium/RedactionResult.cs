namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>A redacted file and how many of its pages had to become images.</summary>
    public sealed record RedactionResult(byte[] Bytes, int PagesAsImages);
}
