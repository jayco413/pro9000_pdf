using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Scanning;
using SkiaSharp;

namespace PdfPro9000.Platform.Tests
{
    public class ScannedImageTests
    {
        [Fact]
        public void DecodesAScannerPng_AtTheScanResolution()
        {
            using var bitmap = new SKBitmap(new SKImageInfo(40, 20, SKColorType.Rgba8888, SKAlphaType.Opaque));
            bitmap.Erase(new SKColor(10, 20, 200));
            using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);

            var page = ScannedImage.Decode(data.ToArray(), 300);

            Assert.Equal((40, 20, 300.0, 300.0), (page.Image.Width, page.Image.Height, page.DpiX, page.DpiY));
            Assert.Equal(new byte[] { 200, 20, 10, 255 }, page.Image.Pixels.AsSpan(0, 4).ToArray());
        }

        [Fact]
        public void DecodesAGrayScan()
        {
            using var bitmap = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Gray8, SKAlphaType.Opaque));
            bitmap.Erase(new SKColor(128, 128, 128));
            using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);

            var page = ScannedImage.Decode(data.ToArray(), 150);

            Assert.Equal(new byte[] { 128, 128, 128, 255 }, page.Image.Pixels.AsSpan(0, 4).ToArray());
        }

        [Fact]
        public void NotAnImage_IsReported()
        {
            Assert.Throws<PdfOperationException>(() => ScannedImage.Decode(new byte[] { 1, 2, 3 }, 200));
        }

        [Fact]
        public async Task ScannedPages_BecomeAPdf()
        {
            using var bitmap = new SKBitmap(new SKImageInfo(850, 1100, SKColorType.Rgba8888, SKAlphaType.Opaque));
            bitmap.Erase(SKColors.White);
            using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            var page = ScannedImage.Decode(data.ToArray(), 100);

            var bytes = await PdfDocumentBuilder.FromImagesAsync(new[] { page, page });

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            Assert.Equal(2, document.PageCount);
            var size = (await document.GetPagesAsync())[0];
            Assert.Equal((612.0, 792.0), (Math.Round(size.Width), Math.Round(size.Height)));
        }
    }
}
