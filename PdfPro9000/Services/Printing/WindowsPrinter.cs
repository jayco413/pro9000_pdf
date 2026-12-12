using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PdfPro9000.Documents;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using RenderOptions = PdfPro9000.Platform.Pdfium.RenderOptions;

namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// Prints through the Windows print system. Sheets are laid out by <see cref="PrintLayoutPlanner"/> and rendered
    /// ahead of the printer, at most two at a time, straight from the open document, so long documents print without
    /// holding every page in memory or copying the file.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class WindowsPrinter
    {
        private const double PrintDpi = 300;
        private const int MaxPixels = 6000;
        private const int SheetsAhead = 2;
        private const double PointsPerHundredth = 72.0 / 100;
        private const float HundredthsPerPoint = 100f / 72;

        /// <summary>Lists the installed printers, with the default printer when Windows has a valid one.</summary>
        public static PrinterList GetPrinters()
        {
            var printers = PrinterSettings.InstalledPrinters.Cast<string>().ToArray();
            var settings = new PrinterSettings();
            return new PrinterList(printers, settings.IsDefaultPrinter && settings.IsValid ? settings.PrinterName : null);
        }

        /// <summary>
        /// Prints the pages laid out as the request's options say.
        /// </summary>
        public static async Task PrintAsync(PdfDocumentSession session, PrintRequest request)
        {
            var settings = CreateSettings(request);
            var pages = request.Pages.Select(index => session.Pages[index]).ToArray();
            var plan = PrintLayoutPlanner.Plan(pages, PaperOf(settings), request.Options);

            using var queue = new BlockingCollection<PrintSheet>();
            using var space = new SemaphoreSlim(SheetsAhead, SheetsAhead);
            using var stop = new CancellationTokenSource();

            // The print system asks for sheets on its own thread and waits for each, so it gets a dedicated thread
            // that takes sheets from the queue while this method renders them.
            var printing = Task.Factory.StartNew(() => RunPrintJob(session, settings, plan, queue, space), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            _ = printing.ContinueWith(_ => stop.Cancel(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            try
            {
                foreach (var side in plan.Sides)
                {
                    await space.WaitAsync(stop.Token);
                    queue.Add(await RenderAsync(session, side, request.Options.Grayscale), stop.Token);
                }
            }
            catch (OperationCanceledException) when (printing.IsCompleted)
            {
                // The print job ended early (an error, or it was canceled); its own result is reported below.
            }
            finally
            {
                queue.CompleteAdding();
            }

            await printing;
        }

        private static PrinterSettings CreateSettings(PrintRequest request)
        {
            var settings = new PrinterSettings
            {
                PrinterName = request.Printer,
                Copies = (short)Math.Clamp(request.Copies, 1, short.MaxValue),
                Collate = true,
            };
            if (!settings.IsValid)
            {
                throw new InvalidOperationException($"The printer \"{request.Printer}\" isn't available.");
            }

            if (request.Options.Duplex != DuplexMode.OneSided)
            {
                if (!settings.CanDuplex)
                {
                    throw new InvalidOperationException($"The printer \"{request.Printer}\" can't print on both sides of the paper. Choose one-sided printing, or another printer.");
                }

                // Windows names duplex by binding edge: Vertical binds on the long edge, Horizontal on the short edge.
                settings.Duplex = request.Options.Duplex == DuplexMode.LongEdge ? Duplex.Vertical : Duplex.Horizontal;
            }
            else
            {
                settings.Duplex = Duplex.Simplex;
            }

            settings.DefaultPageSettings.Color = !request.Options.Grayscale && settings.SupportsColor;
            return settings;
        }

        /// <summary>The printer's default paper, in portrait, converted to points.</summary>
        private static PrintPaper PaperOf(PrinterSettings settings)
        {
            var page = settings.DefaultPageSettings;
            var paper = page.PaperSize;
            var width = Math.Min(paper.Width, paper.Height) * PointsPerHundredth;
            var height = Math.Max(paper.Width, paper.Height) * PointsPerHundredth;
            var area = page.PrintableArea;
            if (width <= 0 || height <= 0 || area.Width <= 0 || area.Height <= 0)
            {
                return PrintPaper.Letter;
            }

            return new PrintPaper(width, height, new ViewRect(area.X * PointsPerHundredth, area.Y * PointsPerHundredth, area.Width * PointsPerHundredth, area.Height * PointsPerHundredth));
        }

        private static void RunPrintJob(PdfDocumentSession session, PrinterSettings settings, PrintPlan plan, BlockingCollection<PrintSheet> queue, SemaphoreSlim space)
        {
            using var document = new PrintDocument { DocumentName = session.DisplayName, PrinterSettings = settings };
            document.DefaultPageSettings.Landscape = plan.Landscape;
            document.DefaultPageSettings.Color = settings.DefaultPageSettings.Color;

            var printed = 0;
            document.PrintPage += (_, e) =>
            {
                if (!queue.TryTake(out var sheet, Timeout.Infinite))
                {
                    e.Cancel = true;
                    return;
                }

                space.Release();
                using (sheet)
                {
                    Draw(e, sheet);
                }

                printed++;
                e.HasMorePages = printed < plan.Sides.Count;
            };
            document.Print();
        }

        private static async Task<PrintSheet> RenderAsync(PdfDocumentSession session, PrintSheetSide side, bool grayscale)
        {
            var images = new List<PlacedImage>(side.Placements.Count);
            try
            {
                foreach (var placement in side.Placements)
                {
                    // Render at print resolution for the size the page prints at, not its full size, so 16-up sheets
                    // don't render 16 full pages.
                    var info = session.Pages[placement.PageIndex];
                    var printedWidth = placement.QuarterTurns % 2 == 1 ? placement.Bounds.Height : placement.Bounds.Width;
                    var scale = printedWidth / Math.Max(1, info.DisplayWidth);
                    var ppp = Math.Min(PrintDpi / 72 * scale, MaxPixels / Math.Max(info.DisplayWidth, info.DisplayHeight));
                    var (width, height) = PdfiumDocument.PixelSize(info, ppp);
                    var pixels = await session.Document.RenderAsync(placement.PageIndex, ppp, new PixelRegion(0, 0, width, height), new RenderOptions(IncludeForms: true, ForPrinting: true, Grayscale: grayscale));
                    images.Add(new PlacedImage(ToBitmap(pixels), placement));
                }
            }
            catch
            {
                images.ForEach(image => image.Dispose());
                throw;
            }

            return new PrintSheet(images);
        }

        private static Bitmap ToBitmap(RenderedPage page)
        {
            var bitmap = new Bitmap(page.Width, page.Height, PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, page.Width, page.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (var y = 0; y < page.Height; y++)
                {
                    Marshal.Copy(page.Pixels, y * page.Stride, data.Scan0 + (y * data.Stride), page.Width * 4);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            return bitmap;
        }

        private static void Draw(PrintPageEventArgs e, PrintSheet sheet)
        {
            var graphics = e.Graphics!;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

            // The graphics origin is the printable area's corner; move it to the paper's corner so placements, which
            // are measured from the paper's edge, land where the plan put them.
            graphics.TranslateTransform(-e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY);
            var paper = graphics.Save();
            foreach (var image in sheet.Images)
            {
                var bounds = image.Placement.Bounds;
                var x = (float)bounds.X * HundredthsPerPoint;
                var y = (float)bounds.Y * HundredthsPerPoint;
                var width = (float)bounds.Width * HundredthsPerPoint;
                var height = (float)bounds.Height * HundredthsPerPoint;
                if (image.Placement.QuarterTurns % 2 == 1)
                {
                    // A clockwise quarter turn puts the image's top-left corner at the placement's top-right.
                    graphics.TranslateTransform(x + width, y);
                    graphics.RotateTransform(90);
                    graphics.DrawImage(image.Image, new RectangleF(0, 0, height, width));
                    graphics.Restore(paper);
                    paper = graphics.Save();
                }
                else
                {
                    graphics.DrawImage(image.Image, new RectangleF(x, y, width, height));
                }
            }
        }
    }
}
