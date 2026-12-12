using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PageLabelTests
    {
        [Theory]
        [InlineData(1, "I")]
        [InlineData(4, "IV")]
        [InlineData(9, "IX")]
        [InlineData(14, "XIV")]
        [InlineData(1994, "MCMXCIV")]
        [InlineData(0, "0")]
        public void Roman(int number, string expected)
        {
            Assert.Equal(expected, PageLabelFormatter.ToRoman(number));
        }

        [Theory]
        [InlineData(1, "A")]
        [InlineData(26, "Z")]
        [InlineData(27, "AA")]
        [InlineData(28, "BB")]
        [InlineData(53, "AAA")]
        public void Letters(int number, string expected)
        {
            Assert.Equal(expected, PageLabelFormatter.ToLetters(number));
        }

        [Fact]
        public void Format_UsesTheCoveringRange()
        {
            var ranges = new[]
            {
                new PageLabelRange(0, PageLabelStyle.LowerRoman),
                new PageLabelRange(4, PageLabelStyle.Decimal),
                new PageLabelRange(10, PageLabelStyle.Decimal, "A-", 1),
                new PageLabelRange(12, PageLabelStyle.None, "Back cover"),
            };

            Assert.Equal("i", PageLabelFormatter.Format(ranges, 0));
            Assert.Equal("iv", PageLabelFormatter.Format(ranges, 3));
            Assert.Equal("1", PageLabelFormatter.Format(ranges, 4));
            Assert.Equal("6", PageLabelFormatter.Format(ranges, 9));
            Assert.Equal("A-2", PageLabelFormatter.Format(ranges, 11));
            Assert.Equal("Back cover", PageLabelFormatter.Format(ranges, 12));
        }

        [Fact]
        public void Format_WithoutRanges_IsThePageNumber()
        {
            Assert.Equal("3", PageLabelFormatter.Format(Array.Empty<PageLabelRange>(), 2));
        }

        [Fact]
        public void Apply_FrontMatterKeepsTheRestNumbered()
        {
            // Roman numerals for the first four pages; page 5 onward stays 5, 6, 7 as before.
            var ranges = PageLabelPlanner.Apply(Array.Empty<PageLabelRange>(), 10, 0, 3, new PageLabelRange(0, PageLabelStyle.LowerRoman));

            Assert.Equal(new[] { "i", "ii", "iii", "iv", "5", "6" }, Enumerable.Range(0, 6).Select(i => PageLabelFormatter.Format(ranges, i)));
        }

        [Fact]
        public void Apply_RestartNumberingAfterFrontMatter()
        {
            var ranges = PageLabelPlanner.Apply(Array.Empty<PageLabelRange>(), 10, 0, 3, new PageLabelRange(0, PageLabelStyle.LowerRoman));
            ranges = PageLabelPlanner.Apply(ranges, 10, 4, 9, new PageLabelRange(0, PageLabelStyle.Decimal));

            Assert.Equal(new[] { "iv", "1", "6" }, new[] { 3, 4, 9 }.Select(i => PageLabelFormatter.Format(ranges, i)));
            Assert.Equal(2, ranges.Count);
        }

        [Fact]
        public void Apply_InTheMiddle_AddsADecimalFirstRange()
        {
            var ranges = PageLabelPlanner.Apply(Array.Empty<PageLabelRange>(), 10, 5, 6, new PageLabelRange(0, PageLabelStyle.UpperLetters, "App. "));

            Assert.Equal(0, ranges[0].StartPage);
            Assert.Equal(new[] { "5", "App. A", "App. B", "8" }, new[] { 4, 5, 6, 7 }.Select(i => PageLabelFormatter.Format(ranges, i)));
        }

        [Fact]
        public void Apply_ReplacesRangesInsideTheRun()
        {
            var existing = new[]
            {
                new PageLabelRange(0, PageLabelStyle.Decimal),
                new PageLabelRange(3, PageLabelStyle.UpperRoman),
                new PageLabelRange(6, PageLabelStyle.LowerLetters),
            };

            var ranges = PageLabelPlanner.Apply(existing, 10, 2, 7, new PageLabelRange(0, PageLabelStyle.Decimal, "X", 50));

            Assert.Equal(new[] { "2", "X50", "X55", "c" }, new[] { 1, 2, 7, 8 }.Select(i => PageLabelFormatter.Format(ranges, i)));
            Assert.DoesNotContain(ranges, range => range.StartPage is > 2 and < 8);
        }

        [Fact]
        public void Apply_PlainNumbersCollapse()
        {
            var ranges = PageLabelPlanner.Apply(Array.Empty<PageLabelRange>(), 5, 0, 4, new PageLabelRange(0, PageLabelStyle.Decimal));

            Assert.True(PageLabelPlanner.IsPlainNumbering(ranges));
        }

        [Fact]
        public void Apply_RejectsPagesOutsideTheDocument()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PageLabelPlanner.Apply(Array.Empty<PageLabelRange>(), 5, 3, 5, new PageLabelRange(0, PageLabelStyle.Decimal)));
            Assert.Throws<ArgumentOutOfRangeException>(() => PageLabelPlanner.Apply(Array.Empty<PageLabelRange>(), 5, 3, 2, new PageLabelRange(0, PageLabelStyle.Decimal)));
        }

        [Fact]
        public void Normalize_SortsAndDropsOutOfRange()
        {
            var ranges = PageLabelPlanner.Normalize(new[]
            {
                new PageLabelRange(7, PageLabelStyle.Decimal),
                new PageLabelRange(0, PageLabelStyle.LowerRoman),
                new PageLabelRange(20, PageLabelStyle.Decimal),
            }, 10);

            Assert.Equal(new[] { 0, 7 }, ranges.Select(range => range.StartPage));
        }
    }
}
