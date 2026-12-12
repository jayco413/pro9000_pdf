using PdfPro9000.Platform.Ocr;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class OcrServiceTests
    {
        [Fact]
        public void LanguageData_IsCopiedBesideTheApp()
        {
            using var ocr = new OcrService();

            Assert.True(ocr.IsAvailable);
        }

        [Fact]
        public async Task Recognize_FindsRenderedWordsWhereTheyAreOnThePage()
        {
            var bytes = await TestDocuments.WithPagesAsync("Quick brown fox");
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var page = (await document.GetPagesAsync())[0];
            const double ppp = 300.0 / 72;
            var (width, height) = PdfiumDocument.PixelSize(page, ppp);
            var image = await document.RenderAsync(0, ppp, new PixelRegion(0, 0, width, height), new RenderOptions());
            using var ocr = new OcrService();

            var words = await ocr.RecognizeAsync(image, ppp);

            Assert.Equal(new[] { "Quick", "brown", "fox" }, words.Select(w => w.Text));
            // The text was written 72 pt from the left edge and 72 pt below the top, in 24 pt type.
            Assert.InRange(words[0].Box.X, 68, 80);
            Assert.InRange(words[0].Box.Y, 66, 100);
        }

        [Fact]
        public void BmpEncoder_CompositesTransparentPixelsOntoWhite()
        {
            // Two pixels, premultiplied BGRA: fully transparent, then opaque pure red.
            var page = new RenderedPage(new byte[] { 0, 0, 0, 0, 0, 0, 255, 255 }, 2, 1, 8);

            var bmp = BmpEncoder.Encode(page);

            Assert.Equal((byte)'B', bmp[0]);
            Assert.Equal(new byte[] { 255, 255, 255, 0, 0, 255 }, bmp[54..60]);
        }
    }
}
