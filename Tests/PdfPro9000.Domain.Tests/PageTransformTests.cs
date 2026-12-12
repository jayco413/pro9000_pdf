using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PageTransformTests
    {
        private static readonly PageInfo Portrait = new(0, 0, 0, 600, 800, 0);

        [Fact]
        public void Unrotated_FlipsYAndScales()
        {
            var view = PageTransform.ToView(Portrait, new PdfPoint(100, 700), 2.0);

            Assert.Equal(new ViewPoint(200, 200), view);
        }

        [Theory]
        [InlineData(1, 1600, 0)]
        [InlineData(2, 1200, 1600)]
        [InlineData(3, 0, 1200)]
        public void Rotations_MoveTheTopLeftCornerClockwise(int rotation, double x, double y)
        {
            var page = Portrait with { Rotation = rotation };

            var view = PageTransform.ToView(page, new PdfPoint(0, 800), 2.0);

            Assert.Equal(x, view.X, 6);
            Assert.Equal(y, view.Y, 6);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void ToPdf_InvertsToView(int rotation)
        {
            var page = new PageInfo(0, 10, 20, 600, 800, rotation);
            var original = new PdfPoint(123.5, 456.25);

            var roundTrip = PageTransform.ToPdf(page, PageTransform.ToView(page, original, 1.75), 1.75);

            Assert.Equal(original.X, roundTrip.X, 6);
            Assert.Equal(original.Y, roundTrip.Y, 6);
        }

        [Fact]
        public void CropBoxOffset_IsRespected()
        {
            var page = new PageInfo(0, 50, 100, 600, 800, 0);

            Assert.Equal(new ViewPoint(0, 0), PageTransform.ToView(page, new PdfPoint(50, 900), 1.0));
        }

        [Fact]
        public void Sideways_SwapsDisplaySize()
        {
            var page = Portrait with { Rotation = 1 };

            Assert.Equal(800, page.DisplayWidth);
            Assert.Equal(600, page.DisplayHeight);
        }

        [Fact]
        public void RectToView_IsNormalized()
        {
            var rect = PageTransform.ToView(Portrait with { Rotation = 2 }, new PdfRect(0, 0, 100, 50), 1.0);

            Assert.Equal(new ViewRect(500, 0, 100, 50), rect);
        }
    }
}
