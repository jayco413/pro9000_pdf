using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfDocumentBuilderTests
    {
        [Fact]
        public async Task FromImages_SizesPagesFromResolution()
        {
            var pixels = new byte[300 * 150 * 4];
            Array.Fill(pixels, (byte)255);
            var image = new PageImage(new RenderedPage(pixels, 300, 150, 1200), 150, 150);

            var bytes = await PdfDocumentBuilder.FromImagesAsync(new[] { image, image });

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var pages = await document.GetPagesAsync();
            Assert.Equal(2, pages.Count);
            Assert.Equal(144, pages[0].Width, 1);
            Assert.Equal(72, pages[0].Height, 1);
        }

        [Fact]
        public async Task Merge_RequiresAtLeastOneFile()
        {
            await Assert.ThrowsAsync<PdfOperationException>(() => PdfDocumentBuilder.MergeAsync(Array.Empty<(byte[], string?)>()));
        }

        [Fact]
        public async Task Blank_CreatesPagesOfTheGivenSize()
        {
            var bytes = await PdfDocumentBuilder.BlankAsync(3, 612, 792);

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var pages = await document.GetPagesAsync();
            Assert.Equal(3, pages.Count);
            Assert.All(pages, page =>
            {
                Assert.Equal(612, page.Width, 1);
                Assert.Equal(792, page.Height, 1);
            });
        }

        [Fact]
        public async Task Blank_RejectsZeroPages()
        {
            await Assert.ThrowsAsync<PdfOperationException>(() => PdfDocumentBuilder.BlankAsync(0, 612, 792));
        }
    }
}
