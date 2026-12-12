using System.Runtime.InteropServices;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Reads the straight horizontal lines and rectangles drawn on a page, including inside form XObjects, for
    /// finding where a flat form expects input.
    /// </summary>
    public sealed class PdfPageGeometryReader
    {
        private const int MaxDepth = 8;
        private const double Flat = 0.75;
        private const double ThinBar = 3;
        private readonly PdfiumDocument _document;

        /// <summary>Reads the drawn shapes of <paramref name="document"/>'s pages.</summary>
        public PdfPageGeometryReader(PdfiumDocument document)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
        }

        /// <summary>The lines and boxes drawn on a page, for finding where a flat form expects input.</summary>
        /// <param name="pageIndex">The zero-based page.</param>
        public Task<PageGeometry> ReadAsync(int pageIndex) => _document.Thread.InvokeAsync(() =>
        {
            var page = _document.GetPage(pageIndex);
            var lines = new List<PdfRect>();
            var boxes = new List<PdfRect>();
            var count = PdfiumNative.FPDFPage_CountObjects(page);
            for (var i = 0; i < count; i++)
            {
                Visit(PdfiumNative.FPDFPage_GetObject(page, i), AffineMatrix.Identity, 0, lines, boxes);
            }

            // Lines come back in one list; upright ones (taller than wide) are the grid's verticals.
            return new PageGeometry(Distinct(lines.Where(l => l.Width >= l.Height).ToList()), Distinct(boxes))
            {
                VerticalLines = Distinct(lines.Where(l => l.Height > l.Width).ToList()),
            };
        });

        private static void Visit(IntPtr pageObject, AffineMatrix parent, int depth, List<PdfRect> lines, List<PdfRect> boxes)
        {
            if (pageObject == IntPtr.Zero)
            {
                return;
            }

            var type = PdfiumNative.FPDFPageObj_GetType(pageObject);
            if (type == PdfiumNative.PageObjForm && depth < MaxDepth)
            {
                var form = Matrix(pageObject).Then(parent);
                var children = PdfiumNative.FPDFFormObj_CountObjects(pageObject);
                for (var i = 0; i < children; i++)
                {
                    Visit(PdfiumNative.FPDFFormObj_GetObject(pageObject, new CULong((nuint)i)), form, depth + 1, lines, boxes);
                }
            }
            else if (type == PdfiumNative.PageObjPath)
            {
                ReadPath(pageObject, Matrix(pageObject).Then(parent), lines, boxes);
            }
        }

        private static AffineMatrix Matrix(IntPtr pageObject) =>
            PdfiumNative.FPDFPageObj_GetMatrix(pageObject, out var m) == 0
                ? AffineMatrix.Identity
                : new AffineMatrix(m.A, m.B, m.C, m.D, m.E, m.F);

        private static void ReadPath(IntPtr path, AffineMatrix matrix, List<PdfRect> lines, List<PdfRect> boxes)
        {
            // A path that is neither filled nor stroked only clips, and draws nothing.
            if (PdfiumNative.FPDFPath_GetDrawMode(path, out var fillMode, out var stroke) == 0 || (fillMode == 0 && stroke == 0))
            {
                return;
            }

            var points = new List<PdfPoint>();
            var curved = false;
            var closed = false;
            var segments = PdfiumNative.FPDFPath_CountSegments(path);
            for (var i = 0; i < segments; i++)
            {
                var segment = PdfiumNative.FPDFPath_GetPathSegment(path, i);
                if (segment == IntPtr.Zero || PdfiumNative.FPDFPathSegment_GetPoint(segment, out var x, out var y) == 0)
                {
                    continue;
                }

                var kind = PdfiumNative.FPDFPathSegment_GetType(segment);
                if (kind == PdfiumNative.SegmentMoveTo && points.Count > 0)
                {
                    AddSubpath(points, curved, closed, fillMode != 0, lines, boxes);
                    points.Clear();
                    curved = false;
                    closed = false;
                }

                curved |= kind == PdfiumNative.SegmentBezierTo;
                closed |= PdfiumNative.FPDFPathSegment_GetClose(segment) != 0;
                points.Add(matrix.Apply(new PdfPoint(x, y)));
            }

            AddSubpath(points, curved, closed, fillMode != 0, lines, boxes);
        }

        private static void AddSubpath(List<PdfPoint> points, bool curved, bool closed, bool filled, List<PdfRect> lines, List<PdfRect> boxes)
        {
            if (curved || points.Count < 2)
            {
                return;
            }

            var corners = points.Count > 1 && Near(points[0], points[^1]) ? points.Take(points.Count - 1).ToList() : points;
            if (corners.Count == 4 && (closed || filled || corners.Count < points.Count) && IsAxisAlignedRectangle(corners, out var rect))
            {
                // A thin filled bar is how many generators draw a line.
                if ((rect.Height <= ThinBar && rect.Width > rect.Height * 4) || (rect.Width <= ThinBar && rect.Height > rect.Width * 4))
                {
                    lines.Add(rect);
                }
                else if (rect.Width > ThinBar && rect.Height > ThinBar)
                {
                    boxes.Add(rect);
                }

                return;
            }

            for (var i = 1; i < points.Count; i++)
            {
                AddIfStraight(points[i - 1], points[i], lines);
            }

            if (closed && points.Count > 2)
            {
                AddIfStraight(points[^1], points[0], lines);
            }
        }

        private static void AddIfStraight(PdfPoint a, PdfPoint b, List<PdfRect> lines)
        {
            if (Math.Abs(a.Y - b.Y) <= Flat && Math.Abs(a.X - b.X) >= 1)
            {
                var y = (a.Y + b.Y) / 2;
                lines.Add(new PdfRect(a.X, y - 0.25, b.X, y + 0.25));
            }
            else if (Math.Abs(a.X - b.X) <= Flat && Math.Abs(a.Y - b.Y) >= 1)
            {
                var x = (a.X + b.X) / 2;
                lines.Add(new PdfRect(x - 0.25, a.Y, x + 0.25, b.Y));
            }
        }

        private static bool IsAxisAlignedRectangle(List<PdfPoint> corners, out PdfRect rect)
        {
            rect = new PdfRect(corners.Min(p => p.X), corners.Min(p => p.Y), corners.Max(p => p.X), corners.Max(p => p.Y));
            for (var i = 0; i < 4; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % 4];
                if (Math.Abs(a.X - b.X) > Flat && Math.Abs(a.Y - b.Y) > Flat)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Near(PdfPoint a, PdfPoint b) => Math.Abs(a.X - b.X) <= 0.01 && Math.Abs(a.Y - b.Y) <= 0.01;

        private static IReadOnlyList<PdfRect> Distinct(List<PdfRect> rects) => rects
            .GroupBy(r => (Math.Round(r.Left), Math.Round(r.Bottom), Math.Round(r.Right), Math.Round(r.Top)))
            .Select(g => g.First())
            .ToList();
    }
}
