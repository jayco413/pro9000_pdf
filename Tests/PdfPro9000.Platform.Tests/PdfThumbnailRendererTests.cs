using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Security;
using PdfPro9000.ShellExtension;

namespace PdfPro9000.Platform.Tests
{
    public class PdfThumbnailRendererTests
    {
        [Fact]
        public async Task Render_FitsTheFirstPageIntoTheRequestedSize()
        {
            var image = PdfThumbnailRenderer.Render(await TestDocuments.WithPagesAsync("Thumbnail", "Second"), 256);

            Assert.NotNull(image);
            Assert.Equal(256, image.Height);
            Assert.Equal(198, image.Width);
            Assert.Equal(image.Width * image.Height * 4, image.Pixels.Length);
            Assert.Contains(image.Pixels.Where((_, i) => i % 4 == 0), b => b < 100);

            // Every row is filled edge to edge: the last pixel of each row is the white page, not unwritten memory.
            for (var y = 0; y < image.Height; y++)
            {
                var last = ((y * image.Width) + image.Width - 1) * 4;
                Assert.True(image.Pixels[last] == 255 && image.Pixels[last + 1] == 255 && image.Pixels[last + 2] == 255, $"Row {y} doesn't reach the right edge.");
            }
        }

        [Fact]
        public async Task Render_UsesTheDisplayedShapeOfARotatedPage()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("Sideways"));
            await new PdfPageEditor(document).RotateAsync(new[] { 0 }, 1);

            var image = PdfThumbnailRenderer.Render(await document.SaveAsync(), 256);

            Assert.NotNull(image);
            Assert.Equal(256, image.Width);
            Assert.Equal(198, image.Height);
        }

        [Fact]
        public async Task Render_ReturnsNullForProtectedOrBrokenFiles()
        {
            var bytes = await TestDocuments.WithPagesAsync("Secret");
            var locked = await new PdfSecurityEditor(new FixedClock()).ProtectAsync(bytes, new ProtectionOptions("pw", "pw", true, true, true), null);

            Assert.Null(PdfThumbnailRenderer.Render(locked, 256));
            Assert.Null(PdfThumbnailRenderer.Render(new byte[] { 1, 2, 3 }, 256));
        }
    }
}
