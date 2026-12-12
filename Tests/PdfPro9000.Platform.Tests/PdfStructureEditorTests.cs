using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;

namespace PdfPro9000.Platform.Tests
{
    public class PdfStructureEditorTests
    {
        [Fact]
        public async Task Outline_RoundTripsThroughPdfium()
        {
            var source = await TestDocuments.WithPagesAsync("one", "two", "three");
            var outline = new[]
            {
                new OutlineItem("Chapter 1", 0, new[] { new OutlineItem("Section 1.1", 1, Array.Empty<OutlineItem>()) }),
                new OutlineItem("Chapter 2", 2, Array.Empty<OutlineItem>()),
            };

            var bytes = await PdfStructureEditor.SetOutlineAsync(source, outline, null);

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var read = await new PdfNavigationReader(document).GetOutlineAsync();
            Assert.Equal(new[] { "Chapter 1", "Chapter 2" }, read.Select(item => item.Title));
            Assert.Equal(new int?[] { 0, 2 }, read.Select(item => item.PageIndex));
            var child = Assert.Single(read[0].Children);
            Assert.Equal("Section 1.1", child.Title);
            Assert.Equal(1, child.PageIndex);
        }

        [Fact]
        public async Task Outline_ReplacesTheOldOne()
        {
            var source = await TestDocuments.WithPagesAsync("one", "two");
            var first = await PdfStructureEditor.SetOutlineAsync(source, new[] { new OutlineItem("Old", 0, Array.Empty<OutlineItem>()) }, null);

            var bytes = await PdfStructureEditor.SetOutlineAsync(first, new[] { new OutlineItem("New", 1, Array.Empty<OutlineItem>()) }, null);

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var read = await new PdfNavigationReader(document).GetOutlineAsync();
            Assert.Equal("New", Assert.Single(read).Title);
        }

        [Fact]
        public async Task Outline_EmptyRemovesBookmarks()
        {
            var source = await TestDocuments.WithPagesAsync("one");
            var withBookmarks = await PdfStructureEditor.SetOutlineAsync(source, new[] { new OutlineItem("A", 0, Array.Empty<OutlineItem>()) }, null);

            var bytes = await PdfStructureEditor.SetOutlineAsync(withBookmarks, Array.Empty<OutlineItem>(), null);

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            Assert.Empty(await new PdfNavigationReader(document).GetOutlineAsync());
        }

        [Fact]
        public async Task Outline_KeepsBookmarksWithoutAPage()
        {
            var source = await TestDocuments.WithPagesAsync("one");

            var bytes = await PdfStructureEditor.SetOutlineAsync(source, new[] { new OutlineItem("Nowhere", null, Array.Empty<OutlineItem>()) }, null);

            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var item = Assert.Single(await new PdfNavigationReader(document).GetOutlineAsync());
            Assert.Equal("Nowhere", item.Title);
        }

        [Fact]
        public async Task PageLabels_RoundTrip()
        {
            var source = await TestDocuments.WithPagesAsync("i", "ii", "1", "2");
            var ranges = new[]
            {
                new PageLabelRange(0, PageLabelStyle.LowerRoman),
                new PageLabelRange(2, PageLabelStyle.Decimal, "Ch-", 5),
            };

            var bytes = await PdfStructureEditor.SetPageLabelsAsync(source, ranges, null);

            Assert.Equal(ranges, await PdfStructureEditor.GetPageLabelsAsync(bytes, null));
        }

        [Fact]
        public async Task PageLabels_NoneWhenAbsent()
        {
            var source = await TestDocuments.WithPagesAsync("one");

            Assert.Empty(await PdfStructureEditor.GetPageLabelsAsync(source, null));
        }

        [Fact]
        public async Task PageLabels_PlainNumbersRemoveThem()
        {
            var source = await TestDocuments.WithPagesAsync("one", "two");
            var labeled = await PdfStructureEditor.SetPageLabelsAsync(source, new[] { new PageLabelRange(0, PageLabelStyle.UpperRoman) }, null);

            var bytes = await PdfStructureEditor.SetPageLabelsAsync(labeled, new[] { new PageLabelRange(0, PageLabelStyle.Decimal) }, null);

            Assert.Empty(await PdfStructureEditor.GetPageLabelsAsync(bytes, null));
        }

        [Fact]
        public async Task PageLabels_MustStartAtTheFirstPage()
        {
            var source = await TestDocuments.WithPagesAsync("one", "two");

            await Assert.ThrowsAsync<PdfOperationException>(() => PdfStructureEditor.SetPageLabelsAsync(source, new[] { new PageLabelRange(1, PageLabelStyle.UpperRoman) }, null));
        }
    }
}
