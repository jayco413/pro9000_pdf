using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ZoomCalculatorTests
    {
        [Fact]
        public void ZoomInAndOut_StepThroughTheList()
        {
            Assert.Equal(1.25, ZoomCalculator.ZoomIn(1.0));
            Assert.Equal(0.75, ZoomCalculator.ZoomOut(1.0));
            Assert.Equal(1.25, ZoomCalculator.ZoomIn(1.1));
            Assert.Equal(ZoomCalculator.MaxZoom, ZoomCalculator.ZoomIn(ZoomCalculator.MaxZoom));
            Assert.Equal(ZoomCalculator.MinZoom, ZoomCalculator.ZoomOut(ZoomCalculator.MinZoom));
        }

        [Fact]
        public void FitWidth_FillsTheViewportWithTheWidestPage()
        {
            var pages = new[] { new PageInfo(0, 0, 0, 612, 792, 0), new PageInfo(1, 0, 0, 792, 612, 0) };

            var zoom = ZoomCalculator.FitWidth(pages, PageViewMode.SingleContinuous, (792 * PageTransform.DipsPerPoint) + 24, 12);

            Assert.Equal(1.0, zoom, 6);
        }

        [Fact]
        public void FitPage_UsesTheTighterDimension()
        {
            var page = new PageInfo(0, 0, 0, 72, 144, 0);

            var zoom = ZoomCalculator.FitPage(page, PageViewMode.SingleContinuous, 1000, (144 * PageTransform.DipsPerPoint) + 24, 12);

            Assert.Equal(1.0, zoom, 6);
        }

        [Theory]
        [InlineData("150", 1.5)]
        [InlineData("150%", 1.5)]
        [InlineData(" 75 % ", 0.75)]
        [InlineData("2x", 2.0)]
        [InlineData("100000", 16.0)]
        public void TryParsePercent_AcceptsCommonForms(string text, double expected)
        {
            Assert.True(ZoomCalculator.TryParsePercent(text, out var zoom));
            Assert.Equal(expected, zoom, 6);
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("-5")]
        [InlineData("0")]
        public void TryParsePercent_RejectsNonsense(string text)
        {
            Assert.False(ZoomCalculator.TryParsePercent(text, out _));
        }

        [Fact]
        public void AnchoredOffset_KeepsThePointUnderThePointer()
        {
            Assert.Equal(250, ZoomCalculator.AnchoredOffset(100, 50, 1.0, 2.0));
            Assert.Equal(0, ZoomCalculator.AnchoredOffset(0, 0, 2.0, 1.0));
        }
    }
}
