using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Adds, lists and removes comments and markup. Everything is written as standard PDF annotations, so other PDF
    /// readers show and edit them.
    /// </summary>
    public sealed class PdfAnnotationEditor
    {
        private readonly PdfiumDocument _document;
        private readonly IClock _clock;

        /// <param name="document">The open document to add comments to.</param>
        /// <param name="clock">Supplies the creation and modification times written on each comment.</param>
        public PdfAnnotationEditor(PdfiumDocument document, IClock clock)
        {
            _document = document;
            _clock = clock;
        }

        /// <summary>
        /// Highlights, underlines or strikes out text. <paramref name="lineRects"/> are the line rectangles of the selection.
        /// </summary>
        public Task AddMarkupAsync(int pageIndex, MarkupKind kind, IReadOnlyList<PdfRect> lineRects, MarkupColor color, string author, string comment = "") =>
            _document.Thread.InvokeAsync(() =>
            {
                if (lineRects.Count == 0)
                {
                    return;
                }

                var subtype = kind switch
                {
                    MarkupKind.Underline => PdfiumNative.AnnotUnderline,
                    MarkupKind.StrikeOut => PdfiumNative.AnnotStrikeOut,
                    _ => PdfiumNative.AnnotHighlight,
                };
                WithNewAnnotation(pageIndex, subtype, author, comment, annotation =>
                {
                    var bounds = lineRects.Aggregate((a, b) => a.Union(b));
                    SetRect(annotation, bounds);
                    SetColor(annotation, color, kind == MarkupKind.Highlight ? (byte)255 : color.A);
                    foreach (var r in lineRects)
                    {
                        var quad = new FsQuadPointsF
                        {
                            X1 = (float)r.Left, Y1 = (float)r.Top,
                            X2 = (float)r.Right, Y2 = (float)r.Top,
                            X3 = (float)r.Left, Y3 = (float)r.Bottom,
                            X4 = (float)r.Right, Y4 = (float)r.Bottom,
                        };
                        PdfiumNative.FPDFAnnot_AppendAttachmentPoints(annotation, quad);
                    }
                });
            });

        /// <summary>
        /// Adds a sticky note at a point.
        /// </summary>
        public Task AddNoteAsync(int pageIndex, PdfPoint point, string text, MarkupColor color, string author) =>
            _document.Thread.InvokeAsync(() => WithNewAnnotation(pageIndex, PdfiumNative.AnnotText, author, text, annotation =>
            {
                // Standard note icon size; the point is the icon's top-left corner, where the user clicked.
                SetRect(annotation, new PdfRect(point.X, point.Y - 20, point.X + 20, point.Y));
                SetColor(annotation, color, 255);
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "Name", "Comment");
            }));

        /// <summary>
        /// Adds freehand ink. Lines and arrows use this too, so they look the same in every viewer.
        /// </summary>
        public Task AddInkAsync(int pageIndex, IReadOnlyList<IReadOnlyList<PdfPoint>> strokes, MarkupColor color, double width, string author) =>
            _document.Thread.InvokeAsync(() =>
            {
                var usable = strokes.Where(s => s.Count > 0).ToList();
                if (usable.Count == 0)
                {
                    return;
                }

                WithNewAnnotation(pageIndex, PdfiumNative.AnnotInk, author, string.Empty, annotation =>
                {
                    SetRect(annotation, ArrowGeometry.Bounds(usable, width));
                    SetColor(annotation, color, color.A);
                    PdfiumNative.FPDFAnnot_SetBorder(annotation, 0, 0, (float)width);
                    foreach (var stroke in usable)
                    {
                        // A single tap still needs two points to draw a dot.
                        var points = stroke.Count == 1 ? new[] { stroke[0], new PdfPoint(stroke[0].X + 0.5, stroke[0].Y) } : stroke.ToArray();
                        PdfiumNative.FPDFAnnot_AddInkStroke(annotation, points.Select(p => new FsPointF { X = (float)p.X, Y = (float)p.Y }).ToArray(), (nuint)points.Length);
                    }
                });
            });

        /// <summary>
        /// Adds a rectangle or ellipse outline.
        /// </summary>
        public Task AddShapeAsync(int pageIndex, ShapeKind kind, PdfRect rect, MarkupColor color, double width, string author, string comment = "")
        {
            if (kind is ShapeKind.Line or ShapeKind.Arrow)
            {
                throw new ArgumentException("Lines and arrows are added with AddLineAsync.", nameof(kind));
            }

            return _document.Thread.InvokeAsync(() => WithNewAnnotation(pageIndex, kind == ShapeKind.Ellipse ? PdfiumNative.AnnotCircle : PdfiumNative.AnnotSquare, author, comment, annotation =>
            {
                SetRect(annotation, rect);
                SetColor(annotation, color, color.A);
                PdfiumNative.FPDFAnnot_SetBorder(annotation, 0, 0, (float)width);
            }));
        }

        /// <summary>
        /// Adds a straight line, with an arrowhead at <paramref name="end"/> when <paramref name="arrow"/> is set.
        /// </summary>
        public Task AddLineAsync(int pageIndex, PdfPoint start, PdfPoint end, bool arrow, MarkupColor color, double width, string author)
        {
            var strokes = new List<IReadOnlyList<PdfPoint>> { new[] { start, end } };
            if (arrow)
            {
                strokes.AddRange(ArrowGeometry.Head(start, end, width));
            }

            return AddInkAsync(pageIndex, strokes, color, width, author);
        }

        /// <summary>
        /// Lists comments and markup on every page, skipping links, form fields and popups, which aren't comments.
        /// </summary>
        public Task<IReadOnlyList<AnnotationInfo>> GetAnnotationsAsync() => _document.Thread.InvokeAsync<IReadOnlyList<AnnotationInfo>>(() =>
        {
            var result = new List<AnnotationInfo>();
            for (var p = 0; p < _document.PageCount; p++)
            {
                var page = _document.GetPage(p);
                var count = PdfiumNative.FPDFPage_GetAnnotCount(page);
                for (var i = 0; i < count; i++)
                {
                    var annotation = PdfiumNative.FPDFPage_GetAnnot(page, i);
                    if (annotation == IntPtr.Zero)
                    {
                        continue;
                    }

                    try
                    {
                        var subtype = PdfiumNative.FPDFAnnot_GetSubtype(annotation);
                        if (subtype is PdfiumNative.AnnotLink or PdfiumNative.AnnotWidget or PdfiumNative.AnnotPopup || subtype <= 0)
                        {
                            continue;
                        }

                        PdfiumNative.FPDFAnnot_GetRect(annotation, out var r);
                        result.Add(new AnnotationInfo(
                            p,
                            i,
                            subtype == PdfiumNative.AnnotPolygon && PdfiumNative.FPDFAnnot_HasKey(annotation, "BE") != 0 ? "Cloud" : SubtypeName(subtype),
                            GetString(annotation, "Contents"),
                            GetString(annotation, "T"),
                            new PdfRect(r.Left, r.Bottom, r.Right, r.Top)));
                    }
                    finally
                    {
                        PdfiumNative.FPDFPage_CloseAnnot(annotation);
                    }
                }
            }

            return result;
        });

        /// <summary>
        /// Deletes an annotation, identified by its page and index as listed by <see cref="GetAnnotationsAsync"/>.
        /// </summary>
        public Task RemoveAsync(int pageIndex, int annotationIndex) => _document.Thread.InvokeAsync(() =>
        {
            if (PdfiumNative.FPDFPage_RemoveAnnot(_document.GetPage(pageIndex), annotationIndex) == 0)
            {
                throw new PdfOperationException("The comment couldn't be deleted.");
            }
        });

        /// <summary>
        /// Replaces the text of a comment.
        /// </summary>
        public Task SetContentsAsync(int pageIndex, int annotationIndex, string text) => _document.Thread.InvokeAsync(() =>
        {
            var annotation = PdfiumNative.FPDFPage_GetAnnot(_document.GetPage(pageIndex), annotationIndex);
            if (annotation == IntPtr.Zero)
            {
                throw new PdfOperationException("The comment no longer exists.");
            }

            try
            {
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "Contents", text);
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "M", PdfDateParser.Format(_clock.Now));
            }
            finally
            {
                PdfiumNative.FPDFPage_CloseAnnot(annotation);
            }
        });

        /// <summary>
        /// Places an image (a signature or picture) as a stamp annotation, so it can be selected, moved and resized
        /// later. Other PDF readers show it as a stamp.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="image">BGRA pixels; transparency is kept.</param>
        /// <param name="displayRect">Target rectangle in points on the displayed page (y down).</param>
        /// <param name="author">Author name.</param>
        /// <param name="contents">Description shown in the Comments pane, such as "Signature".</param>
        public Task AddImageStampAsync(int pageIndex, RenderedPage image, ViewRect displayRect, string author, string contents) =>
            _document.Thread.InvokeAsync(() =>
            {
                var info = _document.GetPageInfo(pageIndex);
                var matrix = PdfContentWriter.ImageMatrix(info, displayRect);
                WithNewAnnotation(pageIndex, PdfiumNative.AnnotStamp, author, contents, annotation =>
                {
                    SetRect(annotation, PageTransform.ToPdf(info, displayRect, 1.0));
                    PdfiumNative.FPDFAnnot_SetStringValue(annotation, "Name", contents.Length > 0 ? contents : "Image");
                    PdfContentWriter.WithImageObject(_document.Handle, image, matrix, obj =>
                    {
                        if (PdfiumNative.FPDFAnnot_AppendObject(annotation, obj) == 0)
                        {
                            throw new PdfOperationException("The image couldn't be added to this page.");
                        }
                    });
                });
            });

        /// <summary>
        /// Moves and resizes a stamp (a placed signature or image) to a new rectangle; its image scales to fit.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="annotationIndex">Index as listed by <see cref="GetAnnotationsAsync"/>.</param>
        /// <param name="rect">The new rectangle in page space.</param>
        public Task ReshapeStampAsync(int pageIndex, int annotationIndex, PdfRect rect) => _document.Thread.InvokeAsync(() =>
        {
            var annotation = PdfiumNative.FPDFPage_GetAnnot(_document.GetPage(pageIndex), annotationIndex);
            if (annotation == IntPtr.Zero)
            {
                throw new PdfOperationException("That stamp is no longer on the page.");
            }

            try
            {
                if (PdfiumNative.FPDFAnnot_GetSubtype(annotation) != PdfiumNative.AnnotStamp)
                {
                    throw new PdfOperationException("Only signatures and images can be resized.");
                }

                if (rect.Width <= 0 || rect.Height <= 0)
                {
                    throw new PdfOperationException("The stamp can't be made that small.");
                }

                // The stamp's appearance is drawn into its rectangle (PDF 32000-1 section 12.5.5), so changing the
                // rectangle alone moves and scales the image, in PDF Pro 9000 and in every other reader.
                SetRect(annotation, rect);
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "M", PdfDateParser.Format(_clock.Now));
            }
            finally
            {
                PdfiumNative.FPDFPage_CloseAnnot(annotation);
            }
        });

        private void WithNewAnnotation(int pageIndex, int subtype, string author, string contents, Action<IntPtr> configure)
        {
            var annotation = PdfiumNative.FPDFPage_CreateAnnot(_document.GetPage(pageIndex), subtype);
            if (annotation == IntPtr.Zero)
            {
                throw new PdfOperationException("The comment couldn't be added to this page.");
            }

            try
            {
                configure(annotation);
                PdfiumNative.FPDFAnnot_SetFlags(annotation, PdfiumNative.AnnotFlagPrint);
                var now = PdfDateParser.Format(_clock.Now);
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "T", author ?? string.Empty);
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "M", now);
                PdfiumNative.FPDFAnnot_SetStringValue(annotation, "CreationDate", now);
                if (!string.IsNullOrEmpty(contents))
                {
                    PdfiumNative.FPDFAnnot_SetStringValue(annotation, "Contents", contents);
                }
            }
            finally
            {
                PdfiumNative.FPDFPage_CloseAnnot(annotation);
            }
        }

        private static void SetRect(IntPtr annotation, PdfRect rect)
        {
            var r = new FsRectF { Left = (float)rect.Left, Bottom = (float)rect.Bottom, Right = (float)rect.Right, Top = (float)rect.Top };
            PdfiumNative.FPDFAnnot_SetRect(annotation, r);
        }

        private static void SetColor(IntPtr annotation, MarkupColor color, byte alpha) =>
            PdfiumNative.FPDFAnnot_SetColor(annotation, 0, color.R, color.G, color.B, alpha);

        private static string GetString(IntPtr annotation, string key) =>
            NativeText.Utf16((buffer, length) => PdfiumNative.FPDFAnnot_GetStringValue(annotation, key, buffer, length));

        private static string SubtypeName(int subtype) => subtype switch
        {
            1 => "Note",
            3 => "Text box",
            4 => "Line",
            5 => "Rectangle",
            6 => "Ellipse",
            7 => "Polygon",
            8 => "Polyline",
            9 => "Highlight",
            10 => "Underline",
            11 => "Squiggly",
            12 => "Strikeout",
            13 => "Stamp",
            14 => "Caret",
            15 => "Drawing",
            17 => "Attachment",
            28 => "Redaction mark",
            _ => "Annotation",
        };
    }
}
