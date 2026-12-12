using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfImageStampTests
    {
        [Fact]
        public async Task PlacedImage_IsAStampDrawnWhereItWasPlaced()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var editor = new PdfAnnotationEditor(document, new FixedClock());

            await editor.AddImageStampAsync(0, SolidImage(40, 20), new ViewRect(100, 100, 80, 40), "Jay", "Signature");

            var stamp = Assert.Single(await editor.GetAnnotationsAsync());
            Assert.Equal("Stamp", stamp.Subtype);
            Assert.Equal("Signature", stamp.Contents);
            AssertRect(new PdfRect(100, 792 - 140, 180, 792 - 100), stamp.Rect);
            var page = await RenderAsync(document);
            Assert.True(IsInk(page, 140, 120), "Expected the image inside its rectangle.");
            Assert.False(IsInk(page, 300, 300), "Expected a blank page away from the image.");
        }

        [Fact]
        public async Task ReshapedStamp_MovesAndScalesItsImage()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var editor = new PdfAnnotationEditor(document, new FixedClock());
            await editor.AddImageStampAsync(0, SolidImage(40, 20), new ViewRect(100, 100, 80, 40), "Jay", "Signature");
            var stamp = Assert.Single(await editor.GetAnnotationsAsync());

            // Twice the size, with its top-left corner at (300, 400) on the displayed page.
            var target = new PdfRect(300, 792 - 480, 460, 792 - 400);
            await editor.ReshapeStampAsync(0, stamp.AnnotationIndex, target);

            AssertRect(target, Assert.Single(await editor.GetAnnotationsAsync()).Rect);
            var page = await RenderAsync(document);
            Assert.False(IsInk(page, 140, 120), "Expected the image gone from its old place.");
            Assert.True(IsInk(page, 310, 410), "Expected the image near its new top-left corner.");
            Assert.True(IsInk(page, 450, 470), "Expected the image to reach its new bottom-right corner.");
        }

        [Fact]
        public async Task ReshapedStamp_SurvivesSaving()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var editor = new PdfAnnotationEditor(document, new FixedClock());
            await editor.AddImageStampAsync(0, SolidImage(40, 20), new ViewRect(100, 100, 80, 40), "Jay", "Signature");
            var target = new PdfRect(300, 312, 460, 392);
            await editor.ReshapeStampAsync(0, 0, target);

            await using var reopened = await PdfiumDocument.OpenAsync(await document.SaveAsync());

            AssertRect(target, Assert.Single(await new PdfAnnotationEditor(reopened, new FixedClock()).GetAnnotationsAsync()).Rect);
            Assert.True(IsInk(await RenderAsync(reopened), 380, 440), "Expected the moved image after reopening.");
        }

        private static RenderedPage SolidImage(int width, int height)
        {
            var pixels = new byte[width * height * 4];
            for (var i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = 120;
                pixels[i + 1] = 30;
                pixels[i + 2] = 10;
                pixels[i + 3] = 255;
            }

            return new RenderedPage(pixels, width, height, width * 4);
        }

        private static Task<RenderedPage> RenderAsync(PdfiumDocument document) =>
            document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());

        /// <summary>True if the pixel at a displayed-page point is the dark blue of the test image.</summary>
        private static bool IsInk(RenderedPage page, int x, int y)
        {
            var i = (y * page.Stride) + (x * 4);
            return page.Pixels[i] > 90 && page.Pixels[i + 2] < 60;
        }

        private static void AssertRect(PdfRect expected, PdfRect actual)
        {
            Assert.Equal(expected.Left, actual.Left, 1);
            Assert.Equal(expected.Bottom, actual.Bottom, 1);
            Assert.Equal(expected.Right, actual.Right, 1);
            Assert.Equal(expected.Top, actual.Top, 1);
        }
    }
}
