using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfiumDocumentTests
    {
        [Fact]
        public async Task Open_ReportsPagesAndLetterSize()
        {
            var bytes = await TestDocuments.WithPagesAsync("First", "Second");
            await using var document = await PdfiumDocument.OpenAsync(bytes);

            var pages = await document.GetPagesAsync();

            Assert.Equal(2, document.PageCount);
            Assert.All(pages, p => Assert.Equal(TestDocuments.LetterWidth, p.Width, 1));
            Assert.All(pages, p => Assert.Equal(TestDocuments.LetterHeight, p.Height, 1));
            Assert.False(document.IsEncrypted);
        }

        [Fact]
        public async Task Rendering_KeepsOnlyAFewPagesLoaded()
        {
            var bytes = await TestDocuments.WithPagesAsync(Enumerable.Range(1, 20).Select(i => $"Page {i}").ToArray());
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var pages = await document.GetPagesAsync();

            foreach (var page in pages)
            {
                var (width, height) = PdfiumDocument.PixelSize(page, 0.25);
                await document.RenderAsync(page.Index, 0.25, new PixelRegion(0, 0, width, height), new RenderOptions());
            }

            Assert.InRange(await document.GetLoadedPageCountAsync(), 1, 8);
            var text = await new PdfTextReader(document).GetPageTextAsync(0);
            Assert.Contains("Page 1", text.Text);
        }

        [Fact]
        public async Task OpenFile_ReadsTheSameDocumentAsBytes()
        {
            var bytes = await TestDocuments.WithPagesAsync("One", "Two", "Three");
            var path = Path.Combine(Path.GetTempPath(), $"pdfpro9000-test-{Guid.NewGuid():N}.pdf");
            await File.WriteAllBytesAsync(path, bytes);
            try
            {
                await using var document = await PdfiumDocument.OpenFileAsync(path);
                Assert.Equal(3, document.PageCount);
                var text = await new PdfTextReader(document).GetPageTextAsync(2);
                Assert.Contains("Three", text.Text);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task OpenFile_RejectsGarbage()
        {
            var path = Path.Combine(Path.GetTempPath(), $"pdfpro9000-test-{Guid.NewGuid():N}.pdf");
            await File.WriteAllBytesAsync(path, new byte[] { 1, 2, 3, 4 });
            try
            {
                await Assert.ThrowsAsync<PdfOperationException>(() => PdfiumDocument.OpenFileAsync(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task Open_RejectsGarbage()
        {
            await Assert.ThrowsAsync<PdfOperationException>(() => PdfiumDocument.OpenAsync(new byte[] { 1, 2, 3, 4 }));
        }

        [Fact]
        public async Task Text_IsExtractedWithBoxesOnThePage()
        {
            var bytes = await TestDocuments.WithPagesAsync("Hello World");
            await using var document = await PdfiumDocument.OpenAsync(bytes);

            var text = await new PdfTextReader(document).GetPageTextAsync(0);

            Assert.Contains("Hello World", text.Text);
            var h = text.Chars[text.Text.IndexOf('H')];
            // Written 72 pt from the left and with its top 72 pt below the top edge.
            Assert.InRange(h.Box.Left, 70, 80);
            Assert.InRange(h.Box.Top, TestDocuments.LetterHeight - 80, TestDocuments.LetterHeight - 60);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public async Task PageTransform_MatchesWhatPdfiumRenders(int quarterTurns)
        {
            var bytes = await TestDocuments.WithPagesAsync("MMMMMMMM");
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            await new PdfPageEditor(document).RotateAsync(new[] { 0 }, quarterTurns);
            var info = (await document.GetPagesAsync())[0];
            var text = await new PdfTextReader(document).GetPageTextAsync(0);
            const double scale = 1.0;
            var (width, height) = PdfiumDocument.PixelSize(info, scale);
            var page = await document.RenderAsync(0, scale, new PixelRegion(0, 0, width, height), new RenderOptions());

            // The middle of the text run, mapped through PageTransform, must land on dark (ink) pixels.
            var box = TextGeometry.LineRects(text, 0, text.Chars.Count).Single();
            var view = PageTransform.ToView(info, box, scale);
            var darkest = 255;
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    var x = (int)(view.X + (view.Width / 2)) + dx;
                    var y = (int)(view.Y + (view.Height / 2)) + dy;
                    darkest = Math.Min(darkest, page.Pixels[(y * page.Stride) + (x * 4)]);
                }
            }

            Assert.Equal(quarterTurns % 2 == 1 ? TestDocuments.LetterHeight : TestDocuments.LetterWidth, width, 1);
            Assert.True(darkest < 128, $"Expected ink at the transformed text position for rotation {quarterTurns}.");
        }

        [Fact]
        public async Task RenderRegion_MatchesTheSamePixelsOfAFullRender()
        {
            var bytes = await TestDocuments.WithPagesAsync("Region test");
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var info = (await document.GetPagesAsync())[0];
            var (width, height) = PdfiumDocument.PixelSize(info, 2.0);
            var full = await document.RenderAsync(0, 2.0, new PixelRegion(0, 0, width, height), new RenderOptions());

            var part = await document.RenderAsync(0, 2.0, new PixelRegion(100, 150, 200, 100), new RenderOptions());

            for (var y = 0; y < part.Height; y += 7)
            {
                for (var x = 0; x < part.Width; x += 7)
                {
                    Assert.Equal(full.Pixels[((y + 150) * full.Stride) + ((x + 100) * 4)], part.Pixels[(y * part.Stride) + (x * 4)]);
                }
            }
        }

        [Fact]
        public async Task Save_RoundTripsAndReloadRestoresSnapshot()
        {
            var bytes = await TestDocuments.WithPagesAsync("One", "Two");
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var snapshot = await document.SaveAsync();
            await new PdfPageEditor(document).DeleteAsync(new[] { 0 });
            Assert.Equal(1, document.PageCount);

            await document.ReloadAsync(snapshot);

            Assert.Equal(2, document.PageCount);
            Assert.Contains("One", (await new PdfTextReader(document).GetPageTextAsync(0)).Text);
        }

        [Fact]
        public async Task Properties_ReportVersionAndPageCount()
        {
            var bytes = await TestDocuments.WithPagesAsync("A");
            await using var document = await PdfiumDocument.OpenAsync(bytes);

            var properties = await new PdfNavigationReader(document).GetPropertiesAsync();

            Assert.Equal(1, properties.PageCount);
            Assert.False(string.IsNullOrEmpty(properties.Version));
            Assert.False(properties.HasForm);
        }
    }
}
