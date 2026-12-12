using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Finds where two renders of a page look different, as rectangles in pixels. The images are compared in small
    /// cells, so anti-aliasing noise doesn't count, and touching changed cells are joined into one area.
    /// </summary>
    public static class PixelDiff
    {
        /// <summary>Changed areas between two BGRA images of the same size.</summary>
        /// <param name="a">The first image's pixels.</param>
        /// <param name="b">The second image's pixels.</param>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        /// <param name="stride">Bytes per row, the same in both.</param>
        /// <param name="cell">Cell size in pixels.</param>
        /// <param name="threshold">How different a pixel's brightest channel must be (0-255) to count.</param>
        public static IReadOnlyList<ViewRect> ChangedAreas(byte[] a, byte[] b, int width, int height, int stride, int cell = 6, int threshold = 48)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);
            var columns = (width + cell - 1) / cell;
            var rows = (height + cell - 1) / cell;
            var changed = new bool[columns, rows];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var at = (y * stride) + (x * 4);
                    var difference = Math.Max(Math.Abs(a[at] - b[at]), Math.Max(Math.Abs(a[at + 1] - b[at + 1]), Math.Abs(a[at + 2] - b[at + 2])));
                    if (difference >= threshold)
                    {
                        changed[x / cell, y / cell] = true;
                    }
                }
            }

            var areas = new List<ViewRect>();
            var seen = new bool[columns, rows];
            var stack = new Stack<(int X, int Y)>();
            for (var cy = 0; cy < rows; cy++)
            {
                for (var cx = 0; cx < columns; cx++)
                {
                    if (!changed[cx, cy] || seen[cx, cy])
                    {
                        continue;
                    }

                    int left = cx, right = cx, top = cy, bottom = cy;
                    stack.Push((cx, cy));
                    seen[cx, cy] = true;
                    while (stack.Count > 0)
                    {
                        var (x, y) = stack.Pop();
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y);

                        // Neighbors one cell apart (including diagonals and a one-cell gap) belong to the same change.
                        for (var dy = -2; dy <= 2; dy++)
                        {
                            for (var dx = -2; dx <= 2; dx++)
                            {
                                var nx = x + dx;
                                var ny = y + dy;
                                if (nx >= 0 && ny >= 0 && nx < columns && ny < rows && changed[nx, ny] && !seen[nx, ny])
                                {
                                    seen[nx, ny] = true;
                                    stack.Push((nx, ny));
                                }
                            }
                        }
                    }

                    var px = left * cell;
                    var py = top * cell;
                    areas.Add(new ViewRect(px, py, Math.Min(width, (right + 1) * cell) - px, Math.Min(height, (bottom + 1) * cell) - py));
                }
            }

            return areas;
        }
    }
}
