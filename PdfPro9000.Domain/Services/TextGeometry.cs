using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Turns runs of characters into highlight rectangles: one rectangle per line of text.
    /// </summary>
    public static class TextGeometry
    {
        /// <summary>
        /// Merges the boxes of characters <paramref name="start"/> (inclusive) to <paramref name="end"/> (exclusive)
        /// into one rectangle per line. Lines may run horizontally or, on rotated pages, vertically in page space.
        /// </summary>
        public static IReadOnlyList<PdfRect> LineRects(PageText text, int start, int end)
        {
            var rects = new List<PdfRect>();
            PdfRect? line = null;
            PdfRect previous = default;
            var direction = LineDirection.Unknown;
            start = Math.Max(0, start);
            end = Math.Min(text.Chars.Count, end);
            for (var i = start; i < end; i++)
            {
                var c = text.Chars[i];
                if (!c.HasBox)
                {
                    continue;
                }

                var next = line is null ? LineDirection.Unknown : Continues(previous, c.Box, direction);
                if (line is { } current && next != LineDirection.Unknown)
                {
                    line = current.Union(c.Box);
                    direction = next;
                }
                else
                {
                    if (line is { } finished)
                    {
                        rects.Add(finished);
                    }

                    line = c.Box;
                    direction = LineDirection.Unknown;
                }

                previous = c.Box;
            }

            if (line is { } last)
            {
                rects.Add(last);
            }

            return rects;
        }

        /// <summary>
        /// The index of the character nearest to a point, preferring characters on the line under the point.
        /// Returns -1 when the page has no positioned text.
        /// </summary>
        public static int NearestChar(PageText text, PdfPoint point)
        {
            var best = -1;
            var bestScore = double.MaxValue;
            for (var i = 0; i < text.Chars.Count; i++)
            {
                var box = text.Chars[i].Box;
                if (!text.Chars[i].HasBox)
                {
                    continue;
                }

                var dx = point.X < box.Left ? box.Left - point.X : point.X > box.Right ? point.X - box.Right : 0;
                var dy = point.Y < box.Bottom ? box.Bottom - point.Y : point.Y > box.Top ? point.Y - box.Top : 0;
                // Weight vertical distance heavily so a point beside a line picks that line, not the line above.
                var score = (dy * 10) + dx;
                if (score < bestScore)
                {
                    best = i;
                    bestScore = score;
                }
            }

            return best;
        }

        /// <summary>
        /// The character range selected by dragging from <paramref name="anchor"/> to <paramref name="focus"/>.
        /// The character under the end point is included when the pointer is past its middle.
        /// </summary>
        public static TextRange SelectionBetween(PageText text, PdfPoint anchor, PdfPoint focus)
        {
            var a = NearestChar(text, anchor);
            var b = NearestChar(text, focus);
            if (a < 0 || b < 0)
            {
                return new TextRange(text.PageIndex, 0, 0);
            }

            var startIndex = Math.Min(a, b);
            var endIndex = Math.Max(a, b);
            var startPoint = a <= b ? anchor : focus;
            var endPoint = a <= b ? focus : anchor;
            var startBox = text.Chars[startIndex].Box;
            var endBox = text.Chars[endIndex].Box;
            var first = startPoint.X > (startBox.Left + startBox.Right) / 2 && startIndex < endIndex ? startIndex + 1 : startIndex;
            var last = endPoint.X >= (endBox.Left + endBox.Right) / 2 || endIndex == startIndex ? endIndex + 1 : endIndex;
            return new TextRange(text.PageIndex, first, Math.Max(first, last));
        }

        /// <summary>
        /// The word around a character, for double-click selection.
        /// </summary>
        public static TextRange WordAt(PageText text, int index)
        {
            if (index < 0 || index >= text.Chars.Count)
            {
                return new TextRange(text.PageIndex, 0, 0);
            }

            if (!char.IsLetterOrDigit(text.Text[index]))
            {
                return new TextRange(text.PageIndex, index, index + 1);
            }

            var start = index;
            var end = index + 1;
            while (start > 0 && char.IsLetterOrDigit(text.Text[start - 1]))
            {
                start--;
            }

            while (end < text.Text.Length && char.IsLetterOrDigit(text.Text[end]))
            {
                end++;
            }

            return new TextRange(text.PageIndex, start, end);
        }

        /// <summary>
        /// The selected text with PDFium's line breaks normalized to the platform newline.
        /// </summary>
        public static string Extract(PageText text, TextRange range)
        {
            var start = Math.Clamp(range.Start, 0, text.Text.Length);
            var end = Math.Clamp(range.End, start, text.Text.Length);
            return text.Text[start..end].Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
        }

        /// <summary>
        /// Whether <paramref name="box"/> continues the line whose last character is <paramref name="previous"/>,
        /// and in which direction. Characters side by side with overlapping heights continue a horizontal line;
        /// characters stacked with overlapping widths continue a vertical one.
        /// </summary>
        private static LineDirection Continues(PdfRect previous, PdfRect box, LineDirection direction)
        {
            if (direction != LineDirection.Vertical && Overlap(previous.Bottom, previous.Top, box.Bottom, box.Top) >= Math.Min(previous.Height, box.Height) * 0.5)
            {
                return LineDirection.Horizontal;
            }

            var gap = Math.Max(box.Bottom - previous.Top, previous.Bottom - box.Top);
            if (direction != LineDirection.Horizontal
                && Overlap(previous.Left, previous.Right, box.Left, box.Right) >= Math.Min(previous.Width, box.Width) * 0.5
                && gap <= Math.Max(previous.Height, box.Height))
            {
                return LineDirection.Vertical;
            }

            return LineDirection.Unknown;
        }

        private static double Overlap(double a1, double a2, double b1, double b2) => Math.Min(a2, b2) - Math.Max(a1, b1);
    }
}
