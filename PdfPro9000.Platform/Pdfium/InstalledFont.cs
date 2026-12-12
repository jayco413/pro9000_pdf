using SkiaSharp;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>A font found on this computer: the typeface, to check which letters it has, and its file's bytes, to embed.</summary>
    internal sealed record InstalledFont(SKTypeface Typeface, byte[] Data);
}
