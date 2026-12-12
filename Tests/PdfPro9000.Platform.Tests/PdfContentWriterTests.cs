using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfContentWriterTests
    {
        [Fact]
        public async Task HeaderFooter_NumbersPages()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A", "B"));
            var options = new HeaderFooterOptions("Page {page} of {total}", PagePosition.BottomCenter, 10, 36, MarkupColor.Black);

            await new PdfContentWriter(document).AddHeaderFooterAsync(options, new[] { 0, 1 }, "file.pdf", DateTimeOffset.Now);

            var reader = new PdfTextReader(document);
            Assert.Contains("Page 1 of 2", (await reader.GetPageTextAsync(0)).Text);
            Assert.Contains("Page 2 of 2", (await reader.GetPageTextAsync(1)).Text);
        }

        [Fact]
        public async Task HeaderFooter_OnARotatedPageReadsAlongTheBottomOfTheDisplayedPage()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            await new PdfPageEditor(document).RotateAsync(new[] { 0 }, 1);
            var options = new HeaderFooterOptions("FOOTER", PagePosition.BottomCenter, 10, 36, MarkupColor.Black);

            await new PdfContentWriter(document).AddHeaderFooterAsync(options, new[] { 0 }, "file.pdf", DateTimeOffset.Now);

            var info = (await document.GetPagesAsync())[0];
            var text = await new PdfTextReader(document).GetPageTextAsync(0);
            var start = text.Text.IndexOf("FOOTER", StringComparison.Ordinal);
            var view = Domain.Services.PageTransform.ToView(info, Domain.Services.TextGeometry.LineRects(text, start, start + 6)[0], 1.0);
            // Near the bottom of the displayed (landscape) page, horizontally centered, and wider than it is tall.
            Assert.InRange(view.Bottom, info.DisplayHeight - 40, info.DisplayHeight - 20);
            Assert.InRange(view.X + (view.Width / 2), (info.DisplayWidth / 2) - 5, (info.DisplayWidth / 2) + 5);
            Assert.True(view.Width > view.Height);
        }

        [Fact]
        public async Task Watermark_AddsText()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));

            await new PdfContentWriter(document).AddWatermarkAsync(new WatermarkOptions("DRAFT", 72, 45, new MarkupColor(200, 0, 0, 80)), new[] { 0 });

            Assert.Contains("DRAFT", (await new PdfTextReader(document).GetPageTextAsync(0)).Text);
        }

        [Fact]
        public async Task AddText_SupportsTextOutsideWinAnsi()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync(string.Empty));

            await new PdfContentWriter(document).AddTextAsync(0, 100, 300, "Ωmega", 14, MarkupColor.Black);

            Assert.Contains("Ωmega", (await new PdfTextReader(document).GetPageTextAsync(0)).Text);
        }

        [Fact]
        public async Task Redact_RemovesTextUnderTheAreaAndKeepsThePage()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("Secret", "Keep"));
            var text = await new PdfTextReader(document).GetPageTextAsync(0);
            var area = Domain.Services.TextGeometry.LineRects(text, 0, text.Chars.Count)[0].Inflate(2);

            await new PdfContentWriter(document).RedactAsync(0, new[] { area }, 72);

            Assert.Equal(2, document.PageCount);
            Assert.DoesNotContain("Secret", (await new PdfTextReader(document).GetPageTextAsync(0)).Text);
            Assert.Contains("Keep", (await new PdfTextReader(document).GetPageTextAsync(1)).Text);
            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());
            var center = ((int)(792 - ((area.Bottom + area.Top) / 2)) * page.Stride) + ((int)((area.Left + area.Right) / 2) * 4);
            Assert.True(page.Pixels[center] < 30, "The redacted area should be black.");
        }

        [Fact]
        public async Task InvisibleText_IsSearchableButNotDrawn()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync(string.Empty));
            var before = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());

            await new PdfContentWriter(document).AddInvisibleTextAsync(0, new[] { new OcrWord("Scanned", new ViewRect(100, 100, 80, 14)) });

            var after = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());
            var text = await new PdfTextReader(document).GetPageTextAsync(0);
            var start = text.Text.IndexOf("Scanned", StringComparison.Ordinal);
            Assert.True(start >= 0);
            var box = Domain.Services.TextGeometry.LineRects(text, start, start + 7)[0];
            Assert.InRange(box.Left, 95, 105);
            Assert.InRange(box.Right, 175, 185);
            Assert.Equal(before.Pixels, after.Pixels);
        }

        [Fact]
        public async Task AddImage_KeepsTransparency()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync(string.Empty));
            // 10x10: left half opaque blue, right half fully transparent.
            var pixels = new byte[10 * 10 * 4];
            for (var y = 0; y < 10; y++)
            {
                for (var x = 0; x < 5; x++)
                {
                    var i = (y * 40) + (x * 4);
                    pixels[i] = 255;
                    pixels[i + 3] = 255;
                }
            }

            await new PdfContentWriter(document).AddImageAsync(0, new RenderedPage(pixels, 10, 10, 40), new ViewRect(100, 100, 100, 100));

            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());
            var blue = (150 * page.Stride) + (120 * 4);
            var clear = (150 * page.Stride) + (180 * 4);
            Assert.True(page.Pixels[blue] > 200 && page.Pixels[blue + 2] < 50, "Opaque half should be blue.");
            Assert.True(page.Pixels[clear] > 200 && page.Pixels[clear + 2] > 200, "Transparent half should show the white page.");
        }
    }
}
