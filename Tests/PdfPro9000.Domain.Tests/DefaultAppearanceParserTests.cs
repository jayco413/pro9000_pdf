using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class DefaultAppearanceParserTests
    {
        [Fact]
        public void ReadsSizeAndRgb()
        {
            Assert.True(DefaultAppearanceParser.TryParse("/Helv 14 Tf 0 0 1 rg", out var size, out var color));
            Assert.Equal(14, size);
            Assert.Equal(new MarkupColor(0, 0, 255), color);
        }

        [Fact]
        public void ReadsGrayAndCmyk()
        {
            Assert.True(DefaultAppearanceParser.TryParse("0.5 g /Helv 9 Tf", out _, out var gray));
            Assert.Equal(new MarkupColor(128, 128, 128), gray);
            Assert.True(DefaultAppearanceParser.TryParse("/Helv 9 Tf 0 1 1 0 k", out _, out var red));
            Assert.Equal(new MarkupColor(255, 0, 0), red);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("0 g")]
        public void WithoutASize_IsFalse(string? appearance)
        {
            Assert.False(DefaultAppearanceParser.TryParse(appearance, out _, out _));
        }

        [Fact]
        public void RoundTripsTheWrittenAppearance()
        {
            var style = TextBoxStyle.Default with { FontSize = 10.5, TextColor = MarkupColor.Red };

            Assert.True(DefaultAppearanceParser.TryParse(CommentAppearance.DefaultAppearance(style), out var size, out var color));
            Assert.Equal(10.5, size);
            Assert.Equal(MarkupColor.Red, color);
        }
    }
}
