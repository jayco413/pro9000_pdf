using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class MiscServiceTests
    {
        [Fact]
        public void RecentFiles_MovesToFrontWithoutDuplicatesAndTrims()
        {
            var list = RecentFilesList.Add(new[] { @"C:\a.pdf", @"C:\b.pdf", @"C:\c.pdf" }, @"c:\B.PDF", 3);

            Assert.Equal(new[] { @"c:\B.PDF", @"C:\a.pdf", @"C:\c.pdf" }, list);
            Assert.Equal(2, RecentFilesList.Add(list, "d", 2).Count);
            Assert.Equal(new[] { @"C:\a.pdf", @"C:\c.pdf" }, RecentFilesList.Remove(list, @"C:\b.pdf"));
        }

        [Fact]
        public void HeaderFooter_ReplacesTokens()
        {
            var text = HeaderFooterFormatter.Format("{FILE}: page {page} of {total}", 2, 9, new FixedClock().Now, "report.pdf");

            Assert.Equal("report.pdf: page 2 of 9", text);
        }

        [Fact]
        public void TabTitle_MarksUnsavedChanges()
        {
            Assert.Equal("a.pdf*", TabTitleFormatter.Tab(Path.Combine(Path.GetTempPath(), "x", "a.pdf"), true));
            Assert.Equal("Untitled", TabTitleFormatter.Tab(null, false));
            Assert.Equal("a.pdf - PDF Pro 9000", TabTitleFormatter.Window("a.pdf", "PDF Pro 9000"));
            Assert.Equal("PDF Pro 9000", TabTitleFormatter.Window(null, "PDF Pro 9000"));
        }

        [Theory]
        [InlineData(512, "512 bytes")]
        [InlineData(1536, "1.5 KB")]
        [InlineData(1468006, "1.4 MB")]
        public void FileSize_UsesTheLargestUnit(long bytes, string prefix)
        {
            Assert.StartsWith(prefix, FileSizeFormatter.Format(bytes));
        }

        [Theory]
        [InlineData("#FFEB3B", 255, 235, 59, 255)]
        [InlineData("fff", 255, 255, 255, 255)]
        [InlineData("#80FF0000", 255, 0, 0, 128)]
        public void MarkupColor_Parses(string text, byte r, byte g, byte b, byte a)
        {
            Assert.True(MarkupColor.TryParse(text, out var color));
            Assert.Equal(new MarkupColor(r, g, b, a), color);
        }

        [Theory]
        [InlineData("")]
        [InlineData("#12345")]
        [InlineData("zzzzzz")]
        public void MarkupColor_RejectsBadValues(string text)
        {
            Assert.False(MarkupColor.TryParse(text, out _));
        }

        [Fact]
        public void MarkupColor_FormatsHex()
        {
            Assert.Equal("#FFEB3B", MarkupColor.Yellow.ToHex());
            Assert.Equal("#80FF0000", new MarkupColor(255, 0, 0, 128).ToHex());
        }

        [Theory]
        [InlineData("Plain ASCII text", true)]
        [InlineData("Café – “quoted” €5", true)]
        [InlineData("Ωmega", false)]
        [InlineData("日本", false)]
        public void WinAnsi_DetectsWhatStandardFontsCanShow(string text, bool expected)
        {
            Assert.Equal(expected, WinAnsiText.CanEncode(text));
        }

        [Fact]
        public void PageOrder_MoveDestinationAccountsForPagesBeforeTheDrop()
        {
            // Moving pages 1 and 2 (zero-based) to the gap after page 4 puts them after what was page 4.
            var destination = PageOrderCalculator.MoveDestination(new[] { 1, 2 }, 5);

            Assert.Equal(3, destination);
            Assert.Equal(new[] { 0, 3, 4, 1, 2, 5 }, PageOrderCalculator.ApplyMove(6, new[] { 1, 2 }, destination));
        }

        [Fact]
        public void PageOrder_MoveToFront()
        {
            Assert.Equal(new[] { 4, 0, 1, 2, 3 }, PageOrderCalculator.ApplyMove(5, new[] { 4 }, PageOrderCalculator.MoveDestination(new[] { 4 }, 0)));
        }
    }
}
