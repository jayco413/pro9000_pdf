using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class GeometryTests
    {
        [Fact]
        public void ArrowHead_PointsBackAlongTheShaft()
        {
            var head = ArrowGeometry.Head(new PdfPoint(0, 0), new PdfPoint(100, 0), 2);

            Assert.Equal(2, head.Count);
            Assert.All(head, stroke => Assert.Equal(new PdfPoint(100, 0), stroke[1]));
            Assert.All(head, stroke => Assert.True(stroke[0].X < 100));
            Assert.True(head[0].First().Y * head[1].First().Y < 0, "The two barbs sit on opposite sides of the shaft.");
        }

        [Fact]
        public void ArrowHead_ZeroLengthHasNoHead()
        {
            Assert.Empty(ArrowGeometry.Head(new PdfPoint(5, 5), new PdfPoint(5, 5), 2));
        }

        [Fact]
        public void Bounds_IncludesStrokeWidth()
        {
            var bounds = ArrowGeometry.Bounds(new[] { (IReadOnlyList<PdfPoint>)new[] { new PdfPoint(10, 10), new PdfPoint(20, 30) } }, 4);

            Assert.Equal(new PdfRect(6, 6, 24, 34), bounds);
        }

        [Fact]
        public void PdfRect_NormalizesAndCombines()
        {
            var a = new PdfRect(10, 20, 0, 0);

            Assert.Equal(0, a.Left);
            Assert.Equal(20, a.Top);
            Assert.True(a.Contains(new PdfPoint(5, 5)));
            Assert.True(a.Intersects(new PdfRect(5, 5, 50, 50)));
            Assert.False(a.Intersects(new PdfRect(11, 0, 12, 1)));
            Assert.Equal(new PdfRect(0, 0, 30, 20), a.Union(new PdfRect(25, 5, 30, 6)));
        }

        [Fact]
        public void HeaderFooterPlacement_BottomCenterOnAnUprightPage()
        {
            var page = new PageInfo(0, 0, 0, 600, 800, 0);

            var placement = TextPlacementCalculator.HeaderFooter(page, PagePosition.BottomCenter, 100, 10, 36);

            Assert.Equal(250, placement.Origin.X, 6);
            Assert.Equal(36, placement.Origin.Y, 6);
            Assert.Equal(0, placement.AngleDegrees);
        }

        [Fact]
        public void HeaderFooterPlacement_TopRightOnARotatedPage()
        {
            var page = new PageInfo(0, 0, 0, 600, 800, 1);

            var placement = TextPlacementCalculator.HeaderFooter(page, PagePosition.TopRight, 100, 10, 36);

            // Displayed page is 800 wide; text starts at x = 664, baseline 46 down. Mapped back into page space.
            var expected = PageTransform.DisplayToPdf(page, 664, 46);
            Assert.Equal(expected, placement.Origin);
            Assert.Equal(90, placement.AngleDegrees);
        }

        [Fact]
        public void WatermarkPlacement_CentersTheText()
        {
            var page = new PageInfo(0, 0, 0, 600, 800, 0);

            var placement = TextPlacementCalculator.Watermark(page, 200, 30, 0);

            Assert.Equal(200, placement.Origin.X, 6);
            Assert.Equal(400 - 10, placement.Origin.Y, 6);
        }
    }
}
