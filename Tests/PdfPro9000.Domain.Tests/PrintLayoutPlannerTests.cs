using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PrintLayoutPlannerTests
    {
        private const double Tolerance = 0.001;
        private static readonly PrintPaper Letter = PrintPaper.Letter;

        [Fact]
        public void Fit_FillsPrintableAreaAndCenters()
        {
            var plan = PrintLayoutPlanner.Plan(new[] { Portrait(0, 306, 396) }, Letter, PrintOptions.Default);

            var side = Assert.Single(plan.Sides);
            Assert.False(plan.Landscape);
            Assert.Equal(612, side.Width);
            var placement = Assert.Single(side.Placements);
            Assert.Equal(0, placement.QuarterTurns);

            // 576 x 756 printable; the half-letter page grows by 576/306 to fill the width.
            var scale = 576.0 / 306;
            Assert.Equal(576, placement.Bounds.Width, Tolerance);
            Assert.Equal(396 * scale, placement.Bounds.Height, Tolerance);
            Assert.Equal(18, placement.Bounds.X, Tolerance);
            Assert.Equal(18 + ((756 - (396 * scale)) / 2), placement.Bounds.Y, Tolerance);
        }

        [Fact]
        public void ActualSize_CentersOnPaperWithoutScaling()
        {
            var options = PrintOptions.Default with { Scaling = PrintScaling.ActualSize };
            var placement = Single(PrintLayoutPlanner.Plan(new[] { Portrait(0, 612, 792) }, Letter, options));

            Assert.Equal(new ViewRect(0, 0, 612, 792), placement.Bounds);
        }

        [Fact]
        public void ShrinkOversized_LeavesSmallPagesAlone()
        {
            var options = PrintOptions.Default with { Scaling = PrintScaling.ShrinkOversized };

            var small = Single(PrintLayoutPlanner.Plan(new[] { Portrait(0, 200, 300) }, Letter, options));
            Assert.Equal(200, small.Bounds.Width, Tolerance);
            Assert.Equal(300, small.Bounds.Height, Tolerance);

            var large = Single(PrintLayoutPlanner.Plan(new[] { Portrait(0, 612, 792) }, Letter, options));
            Assert.Equal(576, large.Bounds.Width, Tolerance);
        }

        [Fact]
        public void Custom_UsesThePercentage()
        {
            var options = PrintOptions.Default with { Scaling = PrintScaling.Custom, CustomPercent = 50 };
            var placement = Single(PrintLayoutPlanner.Plan(new[] { Portrait(0, 612, 792) }, Letter, options));

            Assert.Equal(new ViewRect(153, 198, 306, 396), placement.Bounds);
        }

        [Fact]
        public void LandscapePage_TurnsOnPortraitPaper()
        {
            var placement = Single(PrintLayoutPlanner.Plan(new[] { Portrait(0, 792, 612) }, Letter, PrintOptions.Default));

            Assert.Equal(1, placement.QuarterTurns);
            Assert.True(placement.Bounds.Height > placement.Bounds.Width);
        }

        [Fact]
        public void RotatedPage_UsesDisplayedSize()
        {
            // A portrait crop box shown sideways is a landscape page, so it turns back.
            var page = new PageInfo(0, 0, 0, 612, 792, 1);
            var placement = Single(PrintLayoutPlanner.Plan(new[] { page }, Letter, PrintOptions.Default));

            Assert.Equal(1, placement.QuarterTurns);
        }

        [Fact]
        public void TwoUp_UsesPaperSidewaysSideBySide()
        {
            var pages = Enumerable.Range(0, 3).Select(i => Portrait(i, 612, 792)).ToArray();
            var plan = PrintLayoutPlanner.Plan(pages, Letter, PrintOptions.Default with { PagesPerSheet = 2 });

            Assert.True(plan.Landscape);
            Assert.Equal(2, plan.Sides.Count);
            Assert.Equal(792, plan.Sides[0].Width);
            var first = plan.Sides[0].Placements[0];
            var second = plan.Sides[0].Placements[1];
            Assert.Equal(new[] { 0, 1 }, plan.Sides[0].Placements.Select(p => p.PageIndex));
            Assert.True(first.Bounds.Right <= second.Bounds.X);
            Assert.Equal(first.Bounds.Y, second.Bounds.Y, Tolerance);
            Assert.Single(plan.Sides[1].Placements);
        }

        [Theory]
        [InlineData(4, 2, 2)]
        [InlineData(9, 3, 3)]
        [InlineData(16, 4, 4)]
        public void Grid_OrdersLeftToRightThenDown(int perSheet, int columns, int rows)
        {
            var pages = Enumerable.Range(0, perSheet).Select(i => Portrait(i, 612, 792)).ToArray();
            var plan = PrintLayoutPlanner.Plan(pages, Letter, PrintOptions.Default with { PagesPerSheet = perSheet });

            var placements = Assert.Single(plan.Sides).Placements;
            Assert.False(plan.Landscape);
            Assert.Equal(columns, placements.Select(p => Math.Round(p.Bounds.X)).Distinct().Count());
            Assert.Equal(rows, placements.Select(p => Math.Round(p.Bounds.Y)).Distinct().Count());
            Assert.True(placements[1].Bounds.X > placements[0].Bounds.X);
            Assert.True(placements[columns].Bounds.Y > placements[0].Bounds.Y);
            Assert.All(placements, p => Assert.True(InsidePrintable(p.Bounds, Letter.Printable)));
        }

        [Fact]
        public void SixUp_FitsWithinTheSheet()
        {
            var pages = Enumerable.Range(0, 6).Select(i => Portrait(i, 612, 792)).ToArray();
            var plan = PrintLayoutPlanner.Plan(pages, Letter, PrintOptions.Default with { PagesPerSheet = 6 });

            var side = Assert.Single(plan.Sides);
            var area = new ViewRect(18, 18, side.Width - 36, side.Height - 36);
            Assert.All(side.Placements, p => Assert.True(InsidePrintable(p.Bounds, area)));
            Assert.Equal(6, side.Placements.Select(p => (Math.Round(p.Bounds.X), Math.Round(p.Bounds.Y))).Distinct().Count());
        }

        [Fact]
        public void UnsupportedPagesPerSheet_Throws()
        {
            Assert.Throws<ArgumentException>(() => PrintLayoutPlanner.Plan(new[] { Portrait(0, 612, 792) }, Letter, PrintOptions.Default with { PagesPerSheet = 3 }));
        }

        [Fact]
        public void BookletOrder_EightPages()
        {
            // Sheet 1: front 8|1, back 2|7. Sheet 2: front 6|3, back 4|5.
            Assert.Equal(new[] { 7, 0, 1, 6, 5, 2, 3, 4 }, PrintLayoutPlanner.BookletOrder(8));
        }

        [Fact]
        public void BookletOrder_PadsToMultipleOfFour()
        {
            Assert.Equal(new[] { -1, 0, 1, -1, 5, 2, 3, 4 }, PrintLayoutPlanner.BookletOrder(6));
            Assert.Equal(new[] { -1, 0, -1, -1 }, PrintLayoutPlanner.BookletOrder(1));
            Assert.Empty(PrintLayoutPlanner.BookletOrder(0));
        }

        [Fact]
        public void Booklet_TwoPagesPerSideAroundTheFold()
        {
            var pages = Enumerable.Range(0, 5).Select(i => Portrait(i, 612, 792)).ToArray();
            var plan = PrintLayoutPlanner.Plan(pages, Letter, PrintOptions.Default with { Booklet = true, PagesPerSheet = 4 });

            Assert.True(plan.Landscape);
            Assert.Equal(4, plan.Sides.Count);

            // 5 pages pad to 8: front -|1, back 2|-, front -|3, back 4|5.
            Assert.Equal(new[] { 0 }, plan.Sides[0].Placements.Select(p => p.PageIndex));
            Assert.Equal(new[] { 1 }, plan.Sides[1].Placements.Select(p => p.PageIndex));
            Assert.Equal(new[] { 2 }, plan.Sides[2].Placements.Select(p => p.PageIndex));
            Assert.Equal(new[] { 3, 4 }, plan.Sides[3].Placements.Select(p => p.PageIndex));

            var fold = plan.Sides[0].Width / 2;
            Assert.True(plan.Sides[0].Placements[0].Bounds.X >= fold);
            Assert.True(plan.Sides[1].Placements[0].Bounds.Right <= fold);
            Assert.True(plan.Sides[3].Placements[1].Bounds.X >= fold);
        }

        [Fact]
        public void EmptySelection_PlansNothing()
        {
            Assert.Empty(PrintLayoutPlanner.Plan(Array.Empty<PageInfo>(), Letter, PrintOptions.Default).Sides);
        }

        [Fact]
        public void LargestMargin()
        {
            var paper = new PrintPaper(612, 792, new ViewRect(10, 20, 590, 740));

            Assert.Equal(32, paper.LargestMargin, Tolerance);
        }

        [Fact]
        public void IsOnePageFitted()
        {
            Assert.True(PrintOptions.Default.IsOnePageFitted);
            Assert.True((PrintOptions.Default with { Grayscale = true, Duplex = DuplexMode.LongEdge }).IsOnePageFitted);
            Assert.False((PrintOptions.Default with { PagesPerSheet = 2 }).IsOnePageFitted);
            Assert.False((PrintOptions.Default with { Booklet = true }).IsOnePageFitted);
            Assert.False((PrintOptions.Default with { Scaling = PrintScaling.ActualSize }).IsOnePageFitted);
        }

        private static PageInfo Portrait(int index, double width, double height) => new(index, 0, 0, width, height, 0);

        private static PrintPlacement Single(PrintPlan plan) => Assert.Single(Assert.Single(plan.Sides).Placements);

        private static bool InsidePrintable(ViewRect bounds, ViewRect area) =>
            bounds.X >= area.X - Tolerance && bounds.Y >= area.Y - Tolerance
            && bounds.Right <= area.Right + Tolerance && bounds.Bottom <= area.Bottom + Tolerance;
    }
}
