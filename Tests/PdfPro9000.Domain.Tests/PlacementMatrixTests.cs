using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PlacementMatrixTests
    {
        private const double Tolerance = 0.001;

        [Fact]
        public void Upright_ScalesAndMovesIntoBounds()
        {
            var page = new PageInfo(0, 0, 0, 200, 100, 0);
            var placement = new PrintPlacement(0, new ViewRect(10, 20, 100, 50), 0);

            var matrix = PlacementMatrix.Compute(page, placement, sheetHeight: 500);

            // Page top-left lands on the bounds' top-left; y flips to the sheet's bottom-up space.
            AssertPoint(new PdfPoint(10, 480), matrix.Apply(new PdfPoint(0, 100)));
            AssertPoint(new PdfPoint(110, 430), matrix.Apply(new PdfPoint(200, 0)));
        }

        [Fact]
        public void CropBoxOffset_IsRemoved()
        {
            var page = new PageInfo(0, 50, 60, 200, 100, 0);
            var placement = new PrintPlacement(0, new ViewRect(0, 0, 200, 100), 0);

            var matrix = PlacementMatrix.Compute(page, placement, sheetHeight: 100);

            AssertPoint(new PdfPoint(0, 0), matrix.Apply(new PdfPoint(50, 60)));
            AssertPoint(new PdfPoint(200, 100), matrix.Apply(new PdfPoint(250, 160)));
        }

        [Fact]
        public void QuarterTurn_PutsPageTopLeftAtBoundsTopRight()
        {
            var page = new PageInfo(0, 0, 0, 200, 100, 0);
            var placement = new PrintPlacement(0, new ViewRect(0, 0, 100, 200), 1);

            var matrix = PlacementMatrix.Compute(page, placement, sheetHeight: 200);

            // Page space top-left (0, 100) is the displayed top-left; turned clockwise it is the top-right.
            AssertPoint(new PdfPoint(100, 200), matrix.Apply(new PdfPoint(0, 100)));
            AssertPoint(new PdfPoint(0, 0), matrix.Apply(new PdfPoint(200, 0)));
        }

        [Fact]
        public void PageRotation_MatchesDisplay()
        {
            // Shown rotated 90 degrees clockwise: the crop box's bottom-left becomes the displayed top-left.
            var page = new PageInfo(0, 0, 0, 200, 100, 1);
            var placement = new PrintPlacement(0, new ViewRect(0, 0, 100, 200), 0);

            var matrix = PlacementMatrix.Compute(page, placement, sheetHeight: 200);

            AssertPoint(new PdfPoint(0, 200), matrix.Apply(new PdfPoint(0, 0)));
            AssertPoint(new PdfPoint(100, 0), matrix.Apply(new PdfPoint(200, 100)));
        }

        [Theory]
        [InlineData("copies=1 media=na_letter_8.5x11in sides=one-sided", 612, 792)]
        [InlineData("media=iso_a4_210x297mm", 595.28, 841.89)]
        [InlineData("media=A4,tray-1", 595, 842)]
        [InlineData("PageSize=Legal", 612, 1008)]
        [InlineData("media=custom_11x8.5in", 612, 792)]
        public void MediaSize_Parses(string options, double width, double height)
        {
            Assert.True(MediaSizeParser.TryParse(options, out var parsedWidth, out var parsedHeight));
            Assert.Equal(width, parsedWidth, 0.01);
            Assert.Equal(height, parsedHeight, 0.01);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("copies=1 sides=one-sided")]
        [InlineData("media=envelope-mystery")]
        public void MediaSize_UnknownIsFalse(string? options)
        {
            Assert.False(MediaSizeParser.TryParse(options, out _, out _));
        }

        private static void AssertPoint(PdfPoint expected, PdfPoint actual)
        {
            Assert.Equal(expected.X, actual.X, Tolerance);
            Assert.Equal(expected.Y, actual.Y, Tolerance);
        }
    }
}
