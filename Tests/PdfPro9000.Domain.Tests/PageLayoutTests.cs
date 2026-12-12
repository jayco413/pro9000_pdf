using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PageLayoutTests
    {
        private static IReadOnlyList<PageInfo> Pages(int count, double width = 100, double height = 200) =>
            Enumerable.Range(0, count).Select(i => new PageInfo(i, 0, 0, width, height, 0)).ToArray();

        [Fact]
        public void SingleColumn_StacksPagesWithGaps()
        {
            var layout = PageLayout.Create(Pages(3), 1.0, 500, PageViewMode.SingleContinuous, 10);

            Assert.Equal(new ViewRect(200, 10, 100, 200), layout.PageRect(0));
            Assert.Equal(220, layout.PageRect(1).Y);
            Assert.Equal(10 + (3 * 210), layout.Height);
        }

        [Fact]
        public void TwoColumns_PutsPagesSideBySide()
        {
            var layout = PageLayout.Create(Pages(3), 1.0, 0, PageViewMode.TwoPageContinuous, 10);

            Assert.Equal(layout.PageRect(0).Y, layout.PageRect(1).Y);
            Assert.True(layout.PageRect(1).X > layout.PageRect(0).Right);
            Assert.Equal(layout.PageRect(0).X, layout.PageRect(2).X);
            Assert.Equal(230, layout.Width);
        }

        [Fact]
        public void MixedSizes_AreCenteredInTheColumn()
        {
            var pages = new[] { new PageInfo(0, 0, 0, 200, 100, 0), new PageInfo(1, 0, 0, 100, 100, 0) };

            var layout = PageLayout.Create(pages, 1.0, 0, PageViewMode.SingleContinuous, 10);

            Assert.Equal(layout.PageRect(0).X + 50, layout.PageRect(1).X);
        }

        [Fact]
        public void VisiblePages_ReturnsPagesOverlappingTheBand()
        {
            var layout = PageLayout.Create(Pages(5), 1.0, 500, PageViewMode.SingleContinuous, 10);

            Assert.Equal(new[] { 1, 2 }, layout.VisiblePages(300, 600));
        }

        [Fact]
        public void CurrentPage_IsTheOneCoveringMostOfTheViewport()
        {
            var layout = PageLayout.Create(Pages(5), 1.0, 500, PageViewMode.SingleContinuous, 10);

            Assert.Equal(1, layout.CurrentPage(200, 500));
            Assert.Equal(2, layout.CurrentPage(400, 700));
        }

        [Fact]
        public void PageAt_FindsThePageOrMinusOneInAGap()
        {
            var layout = PageLayout.Create(Pages(2), 1.0, 500, PageViewMode.SingleContinuous, 10);

            Assert.Equal(1, layout.PageAt(250, 300));
            Assert.Equal(-1, layout.PageAt(250, 215));
        }
    }
}
