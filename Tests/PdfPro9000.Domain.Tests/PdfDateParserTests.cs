using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PdfDateParserTests
    {
        [Fact]
        public void Parse_FullDateWithOffset()
        {
            var date = PdfDateParser.Parse("D:20240315143005-05'00'");

            Assert.Equal(new DateTimeOffset(2024, 3, 15, 14, 30, 5, TimeSpan.FromHours(-5)), date);
        }

        [Fact]
        public void Parse_YearOnlyAndUtc()
        {
            Assert.Equal(new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero), PdfDateParser.Parse("D:2020"));
            Assert.Equal(new DateTimeOffset(2021, 6, 2, 10, 0, 0, TimeSpan.Zero), PdfDateParser.Parse("D:202106021000Z"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("yesterday")]
        [InlineData("D:20")]
        public void Parse_ReturnsNullForUnusableText(string? text)
        {
            Assert.Null(PdfDateParser.Parse(text));
        }

        [Fact]
        public void Parse_ClampsOutOfRangeParts()
        {
            Assert.Equal(new DateTimeOffset(2023, 2, 28, 23, 59, 59, TimeSpan.Zero), PdfDateParser.Parse("D:20230231996099"));
        }

        [Fact]
        public void Format_RoundTrips()
        {
            var date = new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.FromMinutes(-330));

            Assert.Equal("D:20261210093000-05'30'", PdfDateParser.Format(date));
            Assert.Equal(date, PdfDateParser.Parse(PdfDateParser.Format(date)));
        }
    }
}
