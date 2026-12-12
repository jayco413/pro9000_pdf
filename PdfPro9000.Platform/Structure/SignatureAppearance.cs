using PdfSharp.Drawing;
using PdfSharp.Pdf.Annotations;
using SkiaSharp;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Draws the visible part of a certificate signature: a thin frame and lines of text. The text is drawn as a
    /// picture so PDFsharp needs no font of its own; the signature itself is unaffected.
    /// </summary>
    internal sealed class SignatureAppearance : IAnnotationAppearanceHandler
    {
        private const float PixelsPerPoint = 4;
        private readonly IReadOnlyList<string> _lines;

        public SignatureAppearance(IReadOnlyList<string> lines)
        {
            _lines = lines;
        }

        public void DrawAppearance(XGraphics gfx, XRect rect)
        {
            ArgumentNullException.ThrowIfNull(gfx);

            // The graphics draw into the appearance's own box, whose top-left is the origin; rect only gives its size.
            gfx.DrawRectangle(new XPen(XColor.FromArgb(30, 136, 229), 1), 0.5, 0.5, rect.Width - 1, rect.Height - 1);
            var png = Render(_lines, rect.Width - 8, rect.Height - 8);
            if (png is null)
            {
                return;
            }

            using var image = XImage.FromStream(new MemoryStream(png));
            gfx.DrawImage(image, 4, 4, rect.Width - 8, rect.Height - 8);
        }

        /// <summary>The lines as a transparent PNG of the given size in points, the text sized to fit.</summary>
        internal static byte[]? Render(IReadOnlyList<string> lines, double widthPoints, double heightPoints)
        {
            var width = (int)Math.Ceiling(widthPoints * PixelsPerPoint);
            var height = (int)Math.Ceiling(heightPoints * PixelsPerPoint);
            if (width < 4 || height < 4 || lines.Count == 0)
            {
                return null;
            }

            using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);
            using var typeface = SKTypeface.FromFamilyName("Arial") ?? SKTypeface.Default;
            using var font = new SKFont(typeface, 12);
            using var paint = new SKPaint { Color = new SKColor(20, 20, 20), IsAntialias = true };

            // As large as fits: the widest line across, every line down.
            var widest = lines.Max(line => font.MeasureText(line));
            var size = Math.Min(height / (lines.Count * 1.25f), widest > 0 ? 12 * width / widest : 12);
            font.Size = Math.Max(1, size);
            var baseline = font.Size;
            foreach (var line in lines)
            {
                canvas.DrawText(line, 0, baseline, SKTextAlign.Left, font, paint);
                baseline += font.Size * 1.25f;
            }

            using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return data?.ToArray();
        }
    }
}
