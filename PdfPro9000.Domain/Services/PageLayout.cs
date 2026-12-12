using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Positions pages in the scrolling document view: one or two columns, centered, with a gap between pages.
    /// </summary>
    public sealed class PageLayout
    {
        private readonly ViewRect[] _rects;

        private PageLayout(ViewRect[] rects, double width, double height, double scale)
        {
            _rects = rects;
            Width = width;
            Height = height;
            Scale = scale;
        }

        /// <summary>Total content width in view units.</summary>
        public double Width { get; }

        /// <summary>Total content height in view units.</summary>
        public double Height { get; }

        /// <summary>View units per point.</summary>
        public double Scale { get; }

        /// <summary>Number of pages laid out.</summary>
        public int PageCount => _rects.Length;

        /// <summary>
        /// Lays out the pages.
        /// </summary>
        /// <param name="pages">Page geometry in document order.</param>
        /// <param name="scale">View units per point (zoom times <see cref="PageTransform.DipsPerPoint"/>).</param>
        /// <param name="viewportWidth">Visible width, used to center narrower content.</param>
        /// <param name="mode">One or two columns.</param>
        /// <param name="gap">Space around and between pages, in view units.</param>
        public static PageLayout Create(IReadOnlyList<PageInfo> pages, double scale, double viewportWidth, PageViewMode mode, double gap = 12)
        {
            var columns = mode == PageViewMode.TwoPageContinuous ? 2 : 1;
            var rects = new ViewRect[pages.Count];
            var rows = (pages.Count + columns - 1) / columns;
            var columnWidths = new double[columns];
            foreach (var page in pages)
            {
                var column = page.Index % columns;
                columnWidths[column] = Math.Max(columnWidths[column], page.DisplayWidth * scale);
            }

            var contentWidth = columnWidths.Sum() + (gap * (columns + 1));
            var width = Math.Max(contentWidth, viewportWidth);
            var left = (width - contentWidth) / 2;
            var y = gap;
            for (var row = 0; row < rows; row++)
            {
                var rowHeight = 0.0;
                var x = left + gap;
                for (var column = 0; column < columns; column++)
                {
                    var index = (row * columns) + column;
                    if (index >= pages.Count)
                    {
                        break;
                    }

                    var w = pages[index].DisplayWidth * scale;
                    var h = pages[index].DisplayHeight * scale;
                    // Center each page in its column so mixed page sizes line up down the middle.
                    rects[index] = new ViewRect(x + ((columnWidths[column] - w) / 2), y, w, h);
                    rowHeight = Math.Max(rowHeight, h);
                    x += columnWidths[column] + gap;
                }

                y += rowHeight + gap;
            }

            return new PageLayout(rects, width, Math.Max(y, gap * 2), scale);
        }

        /// <summary>Where page <paramref name="index"/> sits in the content, in view units.</summary>
        public ViewRect PageRect(int index) => _rects[index];

        /// <summary>
        /// Indices of pages that overlap the given vertical band, in order.
        /// </summary>
        public IReadOnlyList<int> VisiblePages(double top, double bottom)
        {
            var result = new List<int>();
            for (var i = 0; i < _rects.Length; i++)
            {
                if (_rects[i].Bottom >= top && _rects[i].Y <= bottom)
                {
                    result.Add(i);
                }
            }

            return result;
        }

        /// <summary>
        /// The page that counts as "current" for a viewport: the one covering the most of it.
        /// </summary>
        public int CurrentPage(double top, double bottom)
        {
            var best = 0;
            var bestCover = -1.0;
            for (var i = 0; i < _rects.Length; i++)
            {
                var cover = Math.Min(_rects[i].Bottom, bottom) - Math.Max(_rects[i].Y, top);
                if (cover > bestCover + 0.5)
                {
                    best = i;
                    bestCover = cover;
                }
            }

            return best;
        }

        /// <summary>
        /// The page under a point in content coordinates, or -1 when the point is in a gap.
        /// </summary>
        public int PageAt(double x, double y)
        {
            for (var i = 0; i < _rects.Length; i++)
            {
                if (_rects[i].Contains(new ViewPoint(x, y)))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
