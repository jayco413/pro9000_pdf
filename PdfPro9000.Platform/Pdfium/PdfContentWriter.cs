using System.Runtime.InteropServices;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Writes into page content: typed text, images and signatures, headers and footers, watermarks, redaction and the
    /// invisible text layer from text recognition. Unlike comments, this content can't be edited afterwards
    /// (except by undo).
    /// </summary>
    public sealed class PdfContentWriter
    {
        private const double LineSpacing = 1.2;
        private readonly PdfiumDocument _document;

        /// <param name="document">The open document whose pages are written into.</param>
        public PdfContentWriter(PdfiumDocument document)
        {
            _document = document;
        }

        /// <summary>
        /// Adds text (one or more lines) with its top-left corner at a point on the displayed page.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="displayX">Left edge, in points from the displayed page's left edge.</param>
        /// <param name="displayY">Top edge, in points from the displayed page's top edge.</param>
        /// <param name="text">The text; line breaks start new lines.</param>
        /// <param name="fontSize">Font size in points.</param>
        /// <param name="color">Text color.</param>
        public Task AddTextAsync(int pageIndex, double displayX, double displayY, string text, double fontSize, MarkupColor color) =>
            _document.Thread.InvokeAsync(() =>
            {
                var info = _document.GetPageInfo(pageIndex);
                var page = _document.GetPage(pageIndex);
                var lines = text.Replace("\r\n", "\n").Split('\n');
                var font = PdfFontLoader.Load(_document, text);
                try
                {
                    for (var i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Length == 0)
                        {
                            continue;
                        }

                        // The baseline sits about 80% of the font size below the top of each line.
                        var baseline = displayY + (fontSize * 0.8) + (i * fontSize * LineSpacing);
                        var origin = PageTransform.DisplayToPdf(info, displayX, baseline);
                        InsertText(page, font, lines[i], fontSize, color, new TextPlacement(origin, TextPlacementCalculator.UprightAngle(info)), 1.0);
                    }
                }
                finally
                {
                    _document.ReleaseFont(font);
                }

                Commit(page);
            });

        /// <summary>
        /// Places an image (such as a signature or stamp) in a rectangle on the displayed page.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="image">BGRA pixels; transparency is kept.</param>
        /// <param name="displayRect">Target rectangle in points on the displayed page (y down).</param>
        public Task AddImageAsync(int pageIndex, RenderedPage image, ViewRect displayRect) => _document.Thread.InvokeAsync(() =>
        {
            var page = _document.GetPage(pageIndex);
            var matrix = ImageMatrix(_document.GetPageInfo(pageIndex), displayRect);
            InsertImage(_document.Handle, page, image, matrix);
            Commit(page);
        });

        /// <summary>
        /// Adds a header, footer or page numbers to the given pages.
        /// </summary>
        /// <param name="options">Template, position and style.</param>
        /// <param name="pages">Zero-based pages to stamp; numbering counts from the first of them.</param>
        /// <param name="fileName">File name for the {file} token.</param>
        /// <param name="date">Date for the {date} token.</param>
        public Task AddHeaderFooterAsync(HeaderFooterOptions options, IReadOnlyList<int> pages, string fileName, DateTimeOffset date) =>
            _document.Thread.InvokeAsync(() =>
            {
                var ordered = pages.Distinct().OrderBy(p => p).ToList();
                for (var i = 0; i < ordered.Count; i++)
                {
                    var text = HeaderFooterFormatter.Format(options.Template, options.StartNumber + i, options.StartNumber + ordered.Count - 1, date, fileName);
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    var info = _document.GetPageInfo(ordered[i]);
                    var page = _document.GetPage(ordered[i]);
                    var font = PdfFontLoader.Load(_document, text);
                    try
                    {
                        var width = MeasureText(font, text, options.FontSize);
                        var placement = TextPlacementCalculator.HeaderFooter(info, options.Position, width, options.FontSize, options.Margin);
                        InsertText(page, font, text, options.FontSize, options.Color, placement, 1.0);
                    }
                    finally
                    {
                        _document.ReleaseFont(font);
                    }

                    Commit(page);
                }
            });

        /// <summary>
        /// Draws watermark text across the middle of the given pages.
        /// </summary>
        public Task AddWatermarkAsync(WatermarkOptions options, IReadOnlyList<int> pages) => _document.Thread.InvokeAsync(() =>
        {
            foreach (var index in pages.Distinct())
            {
                var info = _document.GetPageInfo(index);
                var page = _document.GetPage(index);
                var font = PdfFontLoader.Load(_document, options.Text);
                try
                {
                    var width = MeasureText(font, options.Text, options.FontSize);
                    var placement = TextPlacementCalculator.Watermark(info, width, options.FontSize, options.Angle);
                    InsertText(page, font, options.Text, options.FontSize, options.Color, placement, 1.0);
                }
                finally
                {
                    _document.ReleaseFont(font);
                }

                Commit(page);
            }
        });

        /// <summary>
        /// Permanently removes everything under the marked areas. The page is rebuilt as an image with the areas
        /// blacked out, so no text, images, comments or form fields survive anywhere on that page (the rest of the
        /// page can no longer be selected as text either).
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="areas">Areas to remove, in page space.</param>
        /// <param name="dpi">Resolution of the rebuilt page.</param>
        public Task RedactAsync(int pageIndex, IReadOnlyList<PdfRect> areas, int dpi) => _document.Thread.InvokeAsync(() =>
        {
            var info = _document.GetPageInfo(pageIndex);
            var scale = dpi / 72.0;
            var (width, height) = PdfiumDocument.PixelSize(info, scale);
            var rendered = RenderForRedaction(pageIndex, scale, width, height);
            foreach (var area in areas)
            {
                var r = PageTransform.ToView(info, area, scale);
                FillBlack(rendered, (int)Math.Floor(r.X), (int)Math.Floor(r.Y), (int)Math.Ceiling(r.Right), (int)Math.Ceiling(r.Bottom));
            }

            _document.ReleasePages();
            var page = PdfiumNative.FPDFPage_New(_document.Handle, pageIndex, info.DisplayWidth, info.DisplayHeight);
            if (page == IntPtr.Zero)
            {
                throw new PdfOperationException("The page couldn't be redacted.");
            }

            try
            {
                InsertImage(_document.Handle, page, rendered, new FsMatrix { A = (float)info.DisplayWidth, D = (float)info.DisplayHeight });
                PdfiumNative.FPDFPage_GenerateContent(page);
            }
            finally
            {
                PdfiumNative.FPDF_ClosePage(page);
            }

            // The new page went in at pageIndex, pushing the original to pageIndex + 1.
            PdfiumNative.FPDFPage_Delete(_document.Handle, pageIndex + 1);
            _document.RefreshPageCount();
        });

        /// <summary>
        /// Adds recognized words as invisible text, so a scanned page can be searched, selected and copied.
        /// </summary>
        public Task AddInvisibleTextAsync(int pageIndex, IReadOnlyList<OcrWord> words) => _document.Thread.InvokeAsync(() =>
        {
            if (words.Count == 0)
            {
                return;
            }

            var info = _document.GetPageInfo(pageIndex);
            var page = _document.GetPage(pageIndex);
            var font = PdfFontLoader.Load(_document, string.Concat(words.Select(w => w.Text)));
            try
            {
                foreach (var word in words.Where(w => !string.IsNullOrWhiteSpace(w.Text) && w.Box.Width > 0 && w.Box.Height > 0))
                {
                    // Size the text to the word's height, then stretch it horizontally to the word's width, so
                    // selecting the hidden text highlights exactly the visible word.
                    var size = word.Box.Height * 0.9;
                    var natural = MeasureText(font, word.Text, size);
                    var stretch = natural > 0 ? word.Box.Width / natural : 1.0;
                    var origin = PageTransform.DisplayToPdf(info, word.Box.X, word.Box.Y + (word.Box.Height * 0.8));
                    var placement = new TextPlacement(origin, TextPlacementCalculator.UprightAngle(info));
                    InsertText(page, font, word.Text, size, MarkupColor.Black, placement, stretch, invisible: true);
                }
            }
            finally
            {
                _document.ReleaseFont(font);
            }

            Commit(page);
        });

        private void Commit(IntPtr page)
        {
            if (PdfiumNative.FPDFPage_GenerateContent(page) == 0)
            {
                throw new PdfOperationException("The page couldn't be updated.");
            }
        }

        private RenderedPage RenderForRedaction(int pageIndex, double scale, int width, int height)
        {
            // Rendered through the public path on the PDFium thread (InvokeAsync runs nested calls inline).
            var task = _document.RenderAsync(pageIndex, scale, new PixelRegion(0, 0, width, height), new RenderOptions(IncludeForms: true, ForPrinting: true));
            return task.GetAwaiter().GetResult();
        }

        private void InsertText(IntPtr page, IntPtr font, string text, double fontSize, MarkupColor color, TextPlacement placement, double stretch, bool invisible = false)
        {
            var obj = PdfiumNative.FPDFPageObj_CreateTextObj(_document.Handle, font, (float)fontSize);
            if (obj == IntPtr.Zero)
            {
                throw new PdfOperationException("Text couldn't be added to the page.");
            }

            PdfiumNative.FPDFText_SetText(obj, text);
            PdfiumNative.FPDFPageObj_SetFillColor(obj, color.R, color.G, color.B, color.A);
            if (invisible)
            {
                PdfiumNative.FPDFTextObj_SetTextRenderMode(obj, PdfiumNative.TextRenderInvisible);
            }

            PdfiumNative.FPDFPageObj_SetMatrix(obj, FsMatrix.Rotation(placement.AngleDegrees, placement.Origin.X, placement.Origin.Y, stretch));
            PdfiumNative.FPDFPage_InsertObject(page, obj);
        }

        private double MeasureText(IntPtr font, string text, double fontSize)
        {
            var obj = PdfiumNative.FPDFPageObj_CreateTextObj(_document.Handle, font, (float)fontSize);
            if (obj == IntPtr.Zero)
            {
                return text.Length * fontSize * 0.5;
            }

            try
            {
                PdfiumNative.FPDFText_SetText(obj, text);
                return PdfiumNative.FPDFPageObj_GetBounds(obj, out var left, out _, out var right, out _) != 0 ? right - left : text.Length * fontSize * 0.5;
            }
            finally
            {
                PdfiumNative.FPDFPageObj_Destroy(obj);
            }
        }

        /// <summary>
        /// The matrix that draws an image upright in a rectangle of the displayed page, whatever the page's rotation.
        /// </summary>
        internal static FsMatrix ImageMatrix(PageInfo info, ViewRect displayRect)
        {
            var angle = TextPlacementCalculator.UprightAngle(info) * Math.PI / 180;
            var origin = PageTransform.DisplayToPdf(info, displayRect.X, displayRect.Bottom);
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            return new FsMatrix
            {
                A = (float)(displayRect.Width * cos),
                B = (float)(displayRect.Width * sin),
                C = (float)(-displayRect.Height * sin),
                D = (float)(displayRect.Height * cos),
                E = (float)origin.X,
                F = (float)origin.Y,
            };
        }

        /// <summary>
        /// Creates an image object from BGRA pixels and adds it to a page. Must be called on the PDFium thread.
        /// </summary>
        internal static void InsertImage(IntPtr document, IntPtr page, RenderedPage image, FsMatrix matrix) =>
            WithImageObject(document, image, matrix, obj => PdfiumNative.FPDFPage_InsertObject(page, obj));

        /// <summary>
        /// Creates an image object from BGRA pixels and hands it to <paramref name="adopt"/>, which must give it an
        /// owner (a page or an annotation). Must be called on the PDFium thread.
        /// </summary>
        internal static void WithImageObject(IntPtr document, RenderedPage image, FsMatrix matrix, Action<IntPtr> adopt)
        {
            var handle = GCHandle.Alloc(image.Pixels, GCHandleType.Pinned);
            var bitmap = IntPtr.Zero;
            var obj = IntPtr.Zero;
            try
            {
                bitmap = PdfiumNative.FPDFBitmap_CreateEx(image.Width, image.Height, PdfiumNative.BitmapBgra, handle.AddrOfPinnedObject(), image.Stride);
                obj = PdfiumNative.FPDFPageObj_NewImageObj(document);
                if (bitmap == IntPtr.Zero || obj == IntPtr.Zero || PdfiumNative.FPDFImageObj_SetBitmap(IntPtr.Zero, 0, obj, bitmap) == 0)
                {
                    throw new PdfOperationException("The image couldn't be added to the page.");
                }

                PdfiumNative.FPDFPageObj_SetMatrix(obj, matrix);
                adopt(obj);
                obj = IntPtr.Zero;
            }
            finally
            {
                if (obj != IntPtr.Zero)
                {
                    PdfiumNative.FPDFPageObj_Destroy(obj);
                }

                if (bitmap != IntPtr.Zero)
                {
                    PdfiumNative.FPDFBitmap_Destroy(bitmap);
                }

                handle.Free();
            }
        }

        private static void FillBlack(RenderedPage image, int left, int top, int right, int bottom)
        {
            left = Math.Clamp(left, 0, image.Width);
            right = Math.Clamp(right, 0, image.Width);
            top = Math.Clamp(top, 0, image.Height);
            bottom = Math.Clamp(bottom, 0, image.Height);
            for (var y = top; y < bottom; y++)
            {
                var row = y * image.Stride;
                for (var x = left; x < right; x++)
                {
                    var i = row + (x * 4);
                    image.Pixels[i] = 0;
                    image.Pixels[i + 1] = 0;
                    image.Pixels[i + 2] = 0;
                    image.Pixels[i + 3] = 255;
                }
            }
        }
    }
}
