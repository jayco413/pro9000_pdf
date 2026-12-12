using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PageRangeParserTests
    {
        [Theory]
        [InlineData("1-3, 5", new[] { 0, 1, 2, 4 })]
        [InlineData("5, 1-3", new[] { 0, 1, 2, 4 })]
        [InlineData("8-", new[] { 7, 8, 9 })]
        [InlineData("-2", new[] { 0, 1 })]
        [InlineData("", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 })]
        [InlineData("all", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 })]
        [InlineData("odd", new[] { 0, 2, 4, 6, 8 })]
        [InlineData("EVEN", new[] { 1, 3, 5, 7, 9 })]
        [InlineData("2;2;3", new[] { 1, 2 })]
        public void TryParse_AcceptsRanges(string text, int[] expected)
        {
            Assert.True(PageRangeParser.TryParse(text, 10, out var pages, out var error), error);
            Assert.Equal(expected, pages);
        }

        [Theory]
        [InlineData("0", "between 1 and 10")]
        [InlineData("11", "between 1 and 10")]
        [InlineData("5-3", "runs backwards")]
        [InlineData("a", "isn't a page number")]
        [InlineData("1-b", "isn't a page range")]
        public void TryParse_ExplainsMistakes(string text, string message)
        {
            Assert.False(PageRangeParser.TryParse(text, 10, out _, out var error));
            Assert.Contains(message, error);
        }

        [Fact]
        public void TryParse_FailsForEmptyDocument()
        {
            Assert.False(PageRangeParser.TryParse("1", 0, out _, out _));
        }

        [Fact]
        public void Format_CompressesRuns()
        {
            Assert.Equal("1-3, 5, 7-8", PageRangeParser.Format(new[] { 7, 0, 1, 2, 4, 6 }));
            Assert.Equal(string.Empty, PageRangeParser.Format(Array.Empty<int>()));
        }
    }
}
