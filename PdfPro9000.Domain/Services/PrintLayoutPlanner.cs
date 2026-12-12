using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Lays the selected pages out on sheets of paper: one page per sheet at the chosen scale, several pages per
    /// sheet in a grid, or a fold-in-half booklet.
    /// </summary>
    public static class PrintLayoutPlanner
    {
        /// <summary>Space left between pages that share a sheet, in points.</summary>
        public const double Gap = 6;

        /// <summary>
        /// Plans the printed sides.
        /// </summary>
        /// <param name="pages">The pages to print, in order, with their geometry.</param>
        /// <param name="paper">The paper in portrait orientation.</param>
        /// <param name="options">Scaling and layout.</param>
        public static PrintPlan Plan(IReadOnlyList<PageInfo> pages, PrintPaper paper, PrintOptions options)
        {
            ArgumentNullException.ThrowIfNull(pages);
            ArgumentNullException.ThrowIfNull(paper);
            ArgumentNullException.ThrowIfNull(options);
            if (pages.Count == 0)
            {
                return new PrintPlan(false, Array.Empty<PrintSheetSide>());
            }

            if (options.Booklet)
            {
                return PlanBooklet(pages, paper);
            }

            if (!PrintOptions.SupportedPagesPerSheet.Contains(options.PagesPerSheet))
            {
                throw new ArgumentException($"{options.PagesPerSheet} pages per sheet isn't supported.", nameof(options));
            }

            return options.PagesPerSheet == 1 ? PlanSingle(pages, paper, options) : PlanGrid(pages, paper, options.PagesPerSheet);
        }

        /// <summary>
        /// The page order of a booklet with <paramref name="pageCount"/> pages, two positions per side: front left,
        /// front right, back left, back right for each sheet. -1 marks a blank position added to fill the last sheet.
        /// </summary>
        public static IReadOnlyList<int> BookletOrder(int pageCount)
        {
            var padded = (pageCount + 3) / 4 * 4;
            var order = new List<int>(padded);
            for (var sheet = 0; sheet < padded / 4; sheet++)
            {
                order.Add(padded - 1 - (2 * sheet));
                order.Add(2 * sheet);
                order.Add((2 * sheet) + 1);
                order.Add(padded - 2 - (2 * sheet));
            }

            return order.Select(position => position < pageCount ? position : -1).ToArray();
        }

        private static PrintPlan PlanSingle(IReadOnlyList<PageInfo> pages, PrintPaper paper, PrintOptions options)
        {
            var area = paper.Printable;
            var sides = new List<PrintSheetSide>(pages.Count);
            foreach (var page in pages)
            {
                var (width, height) = Size(page);

                // Turn landscape pages on portrait paper (and the reverse) so they print as large as possible.
                var turn = width != height && (width > height) != (area.Width > area.Height);
                var placedWidth = turn ? height : width;
                var placedHeight = turn ? width : height;
                var fit = Fit(placedWidth, placedHeight, area.Width, area.Height);
                var scale = options.Scaling switch
                {
                    PrintScaling.ActualSize => 1.0,
                    PrintScaling.ShrinkOversized => Math.Min(1.0, fit),
                    PrintScaling.Custom => Math.Clamp(options.CustomPercent, PrintOptions.MinPercent, PrintOptions.MaxPercent) / 100.0,
                    _ => fit,
                };

                // Fitted pages center in the printable area; pages at a set size center on the paper itself, so
                // "actual size" means the same position whatever the printer's margins are.
                var frame = options.Scaling is PrintScaling.Fit or PrintScaling.ShrinkOversized
                    ? area
                    : new ViewRect(0, 0, paper.Width, paper.Height);
                var bounds = Center(frame, placedWidth * scale, placedHeight * scale);
                sides.Add(new PrintSheetSide(paper.Width, paper.Height, new[] { new PrintPlacement(page.Index, bounds, turn ? 1 : 0) }));
            }

            return new PrintPlan(false, sides);
        }

        private static PrintPlan PlanGrid(IReadOnlyList<PageInfo> pages, PrintPaper paper, int perSheet)
        {
            // Choose the paper orientation and grid shape that print the first page largest. On a tie (2-up on
            // portrait paper with pages turned is the same size as landscape paper with them upright) keep pages upright.
            var (firstWidth, firstHeight) = Size(pages[0]);
            var best = (Landscape: false, Columns: 1, Rows: perSheet, Scale: -1.0, Upright: false);
            foreach (var landscape in new[] { false, true })
            {
                var area = Area(paper, landscape);
                foreach (var (columns, rows) in Grids(perSheet))
                {
                    var cellWidth = CellSize(area.Width, columns);
                    var cellHeight = CellSize(area.Height, rows);
                    var upright = Fit(firstWidth, firstHeight, cellWidth, cellHeight);
                    var turned = Fit(firstHeight, firstWidth, cellWidth, cellHeight);
                    var scale = Math.Max(upright, turned);
                    var isUpright = upright >= turned - 1e-9;
                    if (scale > best.Scale + 1e-9 || (Math.Abs(scale - best.Scale) <= 1e-9 && isUpright && !best.Upright))
                    {
                        best = (landscape, columns, rows, scale, isUpright);
                    }
                }
            }

            var sheetArea = Area(paper, best.Landscape);
            var (sheetWidth, sheetHeight) = best.Landscape ? (paper.Height, paper.Width) : (paper.Width, paper.Height);
            var width = CellSize(sheetArea.Width, best.Columns);
            var height = CellSize(sheetArea.Height, best.Rows);
            var sides = new List<PrintSheetSide>();
            for (var start = 0; start < pages.Count; start += perSheet)
            {
                var placements = new List<PrintPlacement>(perSheet);
                for (var slot = 0; slot < perSheet && start + slot < pages.Count; slot++)
                {
                    var column = slot % best.Columns;
                    var row = slot / best.Columns;
                    var cell = new ViewRect(sheetArea.X + (column * (width + Gap)), sheetArea.Y + (row * (height + Gap)), width, height);
                    placements.Add(PlaceInCell(pages[start + slot], cell));
                }

                sides.Add(new PrintSheetSide(sheetWidth, sheetHeight, placements));
            }

            return new PrintPlan(best.Landscape, sides);
        }

        private static PrintPlan PlanBooklet(IReadOnlyList<PageInfo> pages, PrintPaper paper)
        {
            // A booklet sheet is the paper turned sideways and folded down the middle.
            var area = Area(paper, landscape: true);
            var sheetWidth = paper.Height;
            var sheetHeight = paper.Width;
            var fold = sheetWidth / 2;
            var left = new ViewRect(area.X, area.Y, Math.Max(0, fold - area.X - (Gap / 2)), area.Height);
            var right = new ViewRect(fold + (Gap / 2), area.Y, Math.Max(0, area.Right - fold - (Gap / 2)), area.Height);

            var order = BookletOrder(pages.Count);
            var sides = new List<PrintSheetSide>(order.Count / 2);
            for (var position = 0; position < order.Count; position += 2)
            {
                var placements = new List<PrintPlacement>(2);
                if (order[position] >= 0)
                {
                    placements.Add(PlaceInCell(pages[order[position]], left));
                }

                if (order[position + 1] >= 0)
                {
                    placements.Add(PlaceInCell(pages[order[position + 1]], right));
                }

                sides.Add(new PrintSheetSide(sheetWidth, sheetHeight, placements));
            }

            return new PrintPlan(true, sides);
        }

        /// <summary>Fits a page in a cell, turning it when that prints it larger, and centers it.</summary>
        private static PrintPlacement PlaceInCell(PageInfo page, ViewRect cell)
        {
            var (width, height) = Size(page);
            var upright = Fit(width, height, cell.Width, cell.Height);
            var turned = Fit(height, width, cell.Width, cell.Height);
            var turn = turned > upright + 1e-9;
            var scale = turn ? turned : upright;
            var bounds = Center(cell, (turn ? height : width) * scale, (turn ? width : height) * scale);
            return new PrintPlacement(page.Index, bounds, turn ? 1 : 0);
        }

        /// <summary>
        /// The printable area with the paper used upright or sideways. Sideways, the largest margin is used on every
        /// side, because which edge of the paper becomes the top depends on the printer.
        /// </summary>
        private static ViewRect Area(PrintPaper paper, bool landscape)
        {
            if (!landscape)
            {
                return paper.Printable;
            }

            var margin = paper.LargestMargin;
            return new ViewRect(margin, margin, Math.Max(0, paper.Height - (2 * margin)), Math.Max(0, paper.Width - (2 * margin)));
        }

        private static IEnumerable<(int Columns, int Rows)> Grids(int perSheet)
        {
            for (var columns = 1; columns <= perSheet; columns++)
            {
                if (perSheet % columns == 0)
                {
                    yield return (columns, perSheet / columns);
                }
            }
        }

        private static double CellSize(double length, int count) => Math.Max(0, (length - ((count - 1) * Gap)) / count);

        private static (double Width, double Height) Size(PageInfo page) =>
            (Math.Max(1, page.DisplayWidth), Math.Max(1, page.DisplayHeight));

        private static double Fit(double width, double height, double areaWidth, double areaHeight) =>
            Math.Max(0, Math.Min(areaWidth / width, areaHeight / height));

        private static ViewRect Center(ViewRect frame, double width, double height) =>
            new(frame.X + ((frame.Width - width) / 2), frame.Y + ((frame.Height - height) / 2), width, height);
    }
}
