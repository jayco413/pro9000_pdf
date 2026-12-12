using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;

namespace PdfPro9000.Platform.Tests
{
    public class PdfCommentWriterTests
    {
        private static readonly PdfCommentWriter Writer = new(new FixedClock());

        [Fact]
        public async Task TextBox_IsListedAndDrawn()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400);
            var box = new PdfRect(200, 50, 380, 150);

            var bytes = await Writer.AddTextBoxAsync(source, null, 0, box, "WWWW WWWW", TextBoxStyle.Default, "Jay");

            var comment = Assert.Single(await ListAsync(bytes));
            Assert.Equal("Text box", comment.Subtype);
            Assert.Equal("WWWW WWWW", comment.Contents);
            Assert.Equal("Jay", comment.Author);
            Assert.True(await DarkPixelsAsync(bytes, box) > 50);
        }

        [Fact]
        public async Task TextBox_OnRotatedPageIsDrawn()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400, rotate: 1);
            var box = new PdfRect(200, 50, 300, 300);

            var bytes = await Writer.AddTextBoxAsync(source, null, 0, box, "WWWW", TextBoxStyle.Default with { BorderColor = null }, "Jay");

            Assert.True(await DarkPixelsAsync(bytes, box) > 20);
        }

        [Fact]
        public async Task Callout_DrawsALineToTheTarget()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400);
            var box = new PdfRect(250, 250, 380, 300);

            var bytes = await Writer.AddCalloutAsync(source, null, 0, box, new PdfPoint(250, 100), "Look", TextBoxStyle.Default with { BorderWidth = 2 }, "Jay");

            Assert.Equal("Text box", Assert.Single(await ListAsync(bytes)).Subtype);

            // The line runs straight down from the box's bottom edge to the target.
            Assert.True(await DarkPixelsAsync(bytes, new PdfRect(245, 150, 255, 200), red: true) > 5);
        }

        [Fact]
        public async Task Cloud_IsListedAndDrawnAroundTheArea()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400);
            var inner = new PdfRect(200, 50, 350, 150);

            var bytes = await Writer.AddCloudAsync(source, null, 0, inner, MarkupColor.Red, 1.5, "Jay");

            Assert.Equal("Cloud", Assert.Single(await ListAsync(bytes)).Subtype);
            Assert.True(await DarkPixelsAsync(bytes, new PdfRect(190, 40, 360, 60), red: true) > 20);
            Assert.Equal(0, await DarkPixelsAsync(bytes, new PdfRect(250, 90, 300, 110), red: true));
        }

        [Fact]
        public async Task Stamp_IsListedAndDrawn()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400);
            var box = new PdfRect(200, 50, 360, 100);

            var bytes = await Writer.AddStampAsync(source, null, 0, box, StampKind.Confidential, "Jay");

            var comment = Assert.Single(await ListAsync(bytes));
            Assert.Equal("Stamp", comment.Subtype);
            Assert.Equal("CONFIDENTIAL", comment.Contents);
            Assert.True(await DarkPixelsAsync(bytes, box, red: true) > 100);
        }

        [Fact]
        public async Task SetText_RedrawsTheTextBox()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400);
            var box = new PdfRect(200, 50, 380, 150);
            var style = TextBoxStyle.Default with { BorderColor = null };
            var bytes = await Writer.AddTextBoxAsync(source, null, 0, box, "i", style, "Jay");
            var before = await DarkPixelsAsync(bytes, box);

            var changed = await Writer.SetTextAsync(bytes, null, 0, 0, "WWWW WWWW WWWW");

            Assert.Equal("WWWW WWWW WWWW", Assert.Single(await ListAsync(changed)).Contents);
            Assert.True(await DarkPixelsAsync(changed, box) > before + 50);
        }

        [Fact]
        public async Task Restyle_TextBoxGetsBiggerText()
        {
            var source = TestDocuments.MarkedPage(0, 0, 400, 400);
            var box = new PdfRect(150, 20, 390, 180);
            var bytes = await Writer.AddTextBoxAsync(source, null, 0, box, "WWW", TextBoxStyle.Default, "Jay");
            var before = await DarkPixelsAsync(bytes, box);

            var restyled = await Writer.RestyleAsync(bytes, null, 0, 0, new CommentStyle(MarkupColor.Red, 1, 1, MarkupColor.Black, 36));

            Assert.True(await DarkPixelsAsync(restyled, box) > before * 2);
        }

        [Fact]
        public async Task Restyle_ShapeChangesColor()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.MarkedPage(0, 0, 400, 400));
            var rect = new PdfRect(200, 50, 350, 150);
            await new PdfAnnotationEditor(document, new FixedClock()).AddShapeAsync(0, ShapeKind.Rectangle, rect, MarkupColor.Red, 3, "Jay");
            var bytes = await document.SaveAsync();

            var restyled = await Writer.RestyleAsync(bytes, null, 0, 0, new CommentStyle(MarkupColor.Blue, 3, 1, MarkupColor.Black, 12));

            Assert.True(await DarkPixelsAsync(restyled, rect, blue: true) > 50);
            Assert.Equal(0, await DarkPixelsAsync(restyled, rect, red: true));
        }

        [Fact]
        public async Task ReadStyle_GivesBackWhatRestyleWrote()
        {
            var fallback = new CommentStyle(MarkupColor.Red, 2, 1, MarkupColor.Black, 12);
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.MarkedPage(0, 0, 400, 400));
            await new PdfAnnotationEditor(document, new FixedClock()).AddShapeAsync(0, ShapeKind.Rectangle, new PdfRect(200, 50, 350, 150), MarkupColor.Red, 3, "Jay");
            var shape = await Writer.RestyleAsync(await document.SaveAsync(), null, 0, 0, new CommentStyle(MarkupColor.Blue, 5, 0.5, MarkupColor.Black, 12));
            var textBox = await Writer.RestyleAsync(
                await Writer.AddTextBoxAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, 0, new PdfRect(150, 20, 390, 180), "Hi", TextBoxStyle.Default, "Jay"),
                null, 0, 0, new CommentStyle(MarkupColor.Blue, 2, 0.8, MarkupColor.Red, 20));

            var shapeStyle = await PdfCommentWriter.ReadStyleAsync(shape, null, 0, 0, fallback);
            var textBoxStyle = await PdfCommentWriter.ReadStyleAsync(textBox, null, 0, 0, fallback);

            Assert.Equal(MarkupColor.Blue, shapeStyle.Color);
            Assert.Equal(5, shapeStyle.LineWidth, 3);
            Assert.Equal(0.5, shapeStyle.Opacity, 3);
            Assert.Equal(MarkupColor.Blue, textBoxStyle.Color);
            Assert.Equal(2, textBoxStyle.LineWidth, 3);
            Assert.Equal(0.8, textBoxStyle.Opacity, 3);
            Assert.Equal(MarkupColor.Red, textBoxStyle.TextColor);
            Assert.Equal(20, textBoxStyle.FontSize, 3);
            await Assert.ThrowsAsync<PdfOperationException>(() => PdfCommentWriter.ReadStyleAsync(shape, null, 0, 5, fallback));
        }

        [Fact]
        public async Task Restyle_RubberStampIsRefused()
        {
            var bytes = await Writer.AddStampAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, 0, new PdfRect(200, 50, 360, 100), StampKind.Draft, "Jay");

            await Assert.ThrowsAsync<PdfOperationException>(() => Writer.RestyleAsync(bytes, null, 0, 0, new CommentStyle(MarkupColor.Blue, 1, 1, MarkupColor.Black, 12)));
        }

        [Fact]
        public async Task MissingComment_Throws()
        {
            await Assert.ThrowsAsync<PdfOperationException>(() => Writer.SetTextAsync(TestDocuments.MarkedPage(0, 0, 100, 100), null, 0, 3, "x"));
        }

        private static async Task<IReadOnlyList<AnnotationInfo>> ListAsync(byte[] bytes)
        {
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            return await new PdfAnnotationEditor(document, new FixedClock()).GetAnnotationsAsync();
        }

        /// <summary>Counts dark (or clearly red, or blue) pixels inside a page-space area of page 1, rendered at 1:1.</summary>
        private static async Task<int> DarkPixelsAsync(byte[] bytes, PdfRect area, bool red = false, bool blue = false)
        {
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var info = (await document.GetPagesAsync())[0];
            var (width, height) = PdfiumDocument.PixelSize(info, 1.0);
            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, width, height), new RenderOptions(IncludeForms: false, ForPrinting: true));
            var view = Domain.Services.PageTransform.ToView(info, area, 1.0);
            var count = 0;
            for (var y = (int)Math.Max(0, view.Y); y < (int)Math.Min(page.Height, view.Bottom); y++)
            {
                for (var x = (int)Math.Max(0, view.X); x < (int)Math.Min(page.Width, view.Right); x++)
                {
                    var offset = (y * page.Stride) + (x * 4);
                    int b = page.Pixels[offset], g = page.Pixels[offset + 1], r = page.Pixels[offset + 2];
                    var hit = red ? r > 150 && g < 120 && b < 120
                        : blue ? b > 150 && r < 120
                        : r < 100 && g < 100 && b < 100;
                    count += hit ? 1 : 0;
                }
            }

            return count;
        }
    }
}
