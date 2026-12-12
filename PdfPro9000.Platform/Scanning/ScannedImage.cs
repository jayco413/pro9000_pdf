using PdfPro9000.Platform.Pdfium;
using SkiaSharp;

namespace PdfPro9000.Platform.Scanning
{
    /// <summary>Turns the image file a scanner delivers into page pixels at the resolution it was scanned at.</summary>
    internal static class ScannedImage
    {
        public static PageImage Decode(byte[] encoded, int resolution)
        {
            // SkiaSharp reports undecodable data as a null stream argument, so check with a codec first.
            using (var codec = SKCodec.Create(new SKMemoryStream(encoded)))
            {
                if (codec is null)
                {
                    throw new PdfOperationException("The scanner sent an image that couldn't be read.");
                }
            }

            using var decoded = SKBitmap.Decode(encoded) ?? throw new PdfOperationException("The scanner sent an image that couldn't be read.");
            using var bgra = decoded.ColorType == SKColorType.Bgra8888 && decoded.AlphaType != SKAlphaType.Unpremul
                ? null
                : decoded.Copy(SKColorType.Bgra8888);
            var source = bgra ?? decoded;
            var pixels = source.GetPixelSpan().ToArray();
            return new PageImage(new RenderedPage(pixels, source.Width, source.Height, source.RowBytes), resolution, resolution);
        }
    }
}
