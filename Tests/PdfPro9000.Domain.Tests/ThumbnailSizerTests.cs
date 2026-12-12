using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ThumbnailSizerTests
    {
        [Theory]
        [InlineData(612, 792, 256, 198, 256)]
        [InlineData(792, 612, 256, 256, 198)]
        [InlineData(100, 100, 96, 96, 96)]
        [InlineData(10000, 1, 64, 64, 1)]
        public void Fit_KeepsTheShape(double width, double height, int max, int expectedWidth, int expectedHeight)
        {
            Assert.Equal((expectedWidth, expectedHeight), ThumbnailSizer.Fit(width, height, max));
        }

        [Fact]
        public void Fit_FallsBackToASquareForBadSizes()
        {
            Assert.Equal((32, 32), ThumbnailSizer.Fit(0, 792, 32));
            Assert.Equal((32, 32), ThumbnailSizer.Fit(double.NaN, 792, 32));
        }
    }
}
