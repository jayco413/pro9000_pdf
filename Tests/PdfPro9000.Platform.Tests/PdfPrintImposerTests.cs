using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfPrintImposerTests
    {
        [Fact]
        public async Task Upright_PageLandsInItsBounds()
        {
            var source = TestDocuments.MarkedPage(0, 0, 200, 100);
            var plan = new PrintPlan(false, new[] { Side(200, 100, new PrintPlacement(0, new ViewRect(0, 0, 200, 100), 0)) });

            var page = await RenderFirstAsync(await PdfPrintImposer.ImposeAsync(source, plan));

            Assert.True(IsDark(page, 20, 20));
            Assert.False(IsDark(page, 150, 80));
        }

        [Fact]
        public async Task RotatedPage_PrintsAsDisplayed()
        {
            // Rotated a quarter turn clockwise, the mark shows at the top-right of a 100 x 200 page.
            var source = TestDocuments.MarkedPage(0, 0, 200, 100, rotate: 1);
            var plan = new PrintPlan(false, new[] { Side(100, 200, new PrintPlacement(0, new ViewRect(0, 0, 100, 200), 0)) });

            var page = await RenderFirstAsync(await PdfPrintImposer.ImposeAsync(source, plan));

            Assert.True(IsDark(page, 75, 25));
            Assert.False(IsDark(page, 25, 25));
            Assert.False(IsDark(page, 75, 175));
        }

        [Fact]
        public async Task TurnedPlacement_TurnsClockwise()
        {
            var source = TestDocuments.MarkedPage(0, 0, 200, 100);
            var plan = new PrintPlan(false, new[] { Side(100, 200, new PrintPlacement(0, new ViewRect(0, 0, 100, 200), 1)) });

            var page = await RenderFirstAsync(await PdfPrintImposer.ImposeAsync(source, plan));

            Assert.True(IsDark(page, 75, 25));
            Assert.False(IsDark(page, 25, 25));
        }

        [Fact]
        public async Task OffsetMediaBox_IsMovedIntoPlace()
        {
            var source = TestDocuments.MarkedPage(300, 400, 200, 100);
            var plan = new PrintPlan(false, new[] { Side(400, 200, new PrintPlacement(0, new ViewRect(200, 100, 200, 100), 0)) });

            var page = await RenderFirstAsync(await PdfPrintImposer.ImposeAsync(source, plan));

            Assert.True(IsDark(page, 220, 120));
            Assert.False(IsDark(page, 20, 20));
            Assert.False(IsDark(page, 350, 180));
        }

        [Fact]
        public async Task Plan_GivesOnePagePerSideIncludingBlanks()
        {
            var source = await TestDocuments.WithPagesAsync("one", "two", "three");
            await using (var original = await PdfiumDocument.OpenAsync(source))
            {
                var pages = await original.GetPagesAsync();
                var plan = PrintLayoutPlanner.Plan(pages, PrintPaper.Letter, PrintOptions.Default with { Booklet = true });

                var bytes = await PdfPrintImposer.ImposeAsync(source, plan);

                await using var imposed = await PdfiumDocument.OpenAsync(bytes);
                var sides = await imposed.GetPagesAsync();
                Assert.Equal(2, sides.Count);
                Assert.All(sides, side =>
                {
                    Assert.Equal(792, side.Width, 1);
                    Assert.Equal(612, side.Height, 1);
                });
            }
        }

        [Fact]
        public async Task FormValues_PrintOnTheSheet()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.SimpleForm());
            await document.FormMouseAsync(0, FormMouseAction.Down, new PdfPoint(150, 615), FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Up, new PdfPoint(150, 615), FormKeyModifiers.None);
            await document.FormTextAsync(0, "WWWWWWWWWW", FormKeyModifiers.None);
            await document.FormKillFocusAsync();
            var saved = await document.SaveAsync(removeSecurity: true);
            var plan = new PrintPlan(false, new[] { Side(612, 792, new PrintPlacement(0, new ViewRect(0, 0, 612, 792), 0)) });

            var page = await RenderFirstAsync(await PdfPrintImposer.ImposeAsync(saved, plan), forms: false);

            // The field spans x 100-300 and y 162-192 from the top; typed text darkens part of it.
            var dark = 0;
            for (var x = 100; x < 300; x++)
            {
                for (var y = 165; y < 190; y++)
                {
                    dark += IsDark(page, x, y) ? 1 : 0;
                }
            }

            Assert.True(dark > 50, $"Expected the typed value on the sheet, found {dark} dark pixels.");
        }

        [Fact]
        public async Task EmptyPlan_Throws()
        {
            await Assert.ThrowsAsync<PdfOperationException>(() => PdfPrintImposer.ImposeAsync(TestDocuments.MarkedPage(0, 0, 10, 10), new PrintPlan(false, Array.Empty<PrintSheetSide>())));
        }

        private static PrintSheetSide Side(double width, double height, params PrintPlacement[] placements) => new(width, height, placements);

        private static async Task<RenderedPage> RenderFirstAsync(byte[] bytes, bool forms = true)
        {
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var info = (await document.GetPagesAsync())[0];
            var (width, height) = PdfiumDocument.PixelSize(info, 1.0);
            return await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, width, height), new RenderOptions(IncludeForms: forms, ForPrinting: true));
        }

        private static bool IsDark(RenderedPage page, int x, int y)
        {
            var offset = (y * page.Stride) + (x * 4);
            return page.Pixels[offset] < 100 && page.Pixels[offset + 1] < 100 && page.Pixels[offset + 2] < 100;
        }
    }
}
