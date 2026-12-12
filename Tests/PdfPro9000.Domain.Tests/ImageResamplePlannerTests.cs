using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ImageResamplePlannerTests
    {
        [Fact]
        public void ScalesASharpImageToTheTarget()
        {
            // 3000 px over 5 inches is 600 ppi; at 150 ppi it needs 750 px.
            Assert.Equal((750, 500), ImageResamplePlanner.Plan(3000, 2000, 360, 240, ReduceSizeOptions.Balanced));
        }

        [Fact]
        public void LeavesImagesNearTheTargetAlone()
        {
            // 180 ppi is within the tolerance of 150.
            Assert.Null(ImageResamplePlanner.Plan(900, 600, 360, 240, ReduceSizeOptions.Balanced));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(-5, 10)]
        public void LeavesUndrawnImagesAlone(double width, double height)
        {
            Assert.Null(ImageResamplePlanner.Plan(3000, 2000, width, height, ReduceSizeOptions.Balanced));
        }

        [Fact]
        public void UsesTheLessDetailedDirection()
        {
            // Stretched: 600 ppi across but 300 ppi down. Scaling keeps the shape, so the 300 ppi direction sets it.
            Assert.Equal((750, 500), ImageResamplePlanner.Plan(1500, 1000, 180, 240, ReduceSizeOptions.Balanced));
        }
    }
}
