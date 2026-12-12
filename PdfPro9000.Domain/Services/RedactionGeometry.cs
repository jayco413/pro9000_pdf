using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Decides what a redaction mark removes. A character goes when a mark covers a quarter of its box or its middle,
    /// so a glyph half under the box can't be read back from the file; a shape or image goes when marks cover it whole.
    /// </summary>
    public static class RedactionGeometry
    {
        private const double CharShare = 0.25;

        /// <summary>
        /// Paths thinner than this (rules and borders, whose bounds include the stroke width) show nothing readable where
        /// a mark covers them.
        /// </summary>
        private const double HairlinePoints = 3;

        /// <summary>Paths at least this share of the page across and down are backgrounds and frames.</summary>
        private const double BackgroundShare = 0.5;

        /// <summary>
        /// The most segments a rule, background or frame has: a rectangle with rounded corners takes about a dozen.
        /// Text drawn as outlines takes many per letter, so a big path with more segments may be a whole paragraph.
        /// </summary>
        private const int SimplePathSegments = 16;

        /// <summary>
        /// Whether a path that a mark covers only in part may stay on the page under the black box. Vector art can't be
        /// cut, and the part under the box could be uncovered by deleting the box, so only paths that can't hold
        /// anything readable stay: simple hairline rules, and simple backgrounds or frames spanning most of the page.
        /// Anything else (text drawn as outlines, signatures, charts) makes the page fall back to an image.
        /// </summary>
        /// <param name="bounds">The path's bounds, stroke included.</param>
        /// <param name="segments">How many segments the path has; paths of unknown size count as complex.</param>
        /// <param name="pageWidth">The page's width in points.</param>
        /// <param name="pageHeight">The page's height in points.</param>
        public static bool PathCanStay(PdfRect bounds, int segments, double pageWidth, double pageHeight) =>
            segments > 0
            && segments <= SimplePathSegments
            && (bounds.Width < HairlinePoints
                || bounds.Height < HairlinePoints
                || (bounds.Width >= pageWidth * BackgroundShare && bounds.Height >= pageHeight * BackgroundShare));

        /// <summary>True when a mark covers the middle of a character's box or at least a quarter of its area. Characters without a box are never removed.</summary>
        public static bool RemovesChar(PdfRect box, IReadOnlyList<PdfRect> areas)
        {
            ArgumentNullException.ThrowIfNull(areas);
            if (box.IsEmpty)
            {
                return false;
            }

            var middle = new PdfPoint((box.Left + box.Right) / 2, (box.Bottom + box.Top) / 2);
            var boxArea = box.Width * box.Height;
            foreach (var area in areas)
            {
                if (area.Contains(middle) || Overlap(box, area) >= boxArea * CharShare)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when one mark covers <paramref name="bounds"/> entirely.</summary>
        public static bool Covers(PdfRect bounds, IReadOnlyList<PdfRect> areas)
        {
            ArgumentNullException.ThrowIfNull(areas);
            return areas.Any(area => area.Left <= bounds.Left && area.Right >= bounds.Right && area.Bottom <= bounds.Bottom && area.Top >= bounds.Top);
        }

        /// <summary>True when any mark overlaps <paramref name="bounds"/> at all.</summary>
        public static bool Touches(PdfRect bounds, IReadOnlyList<PdfRect> areas)
        {
            ArgumentNullException.ThrowIfNull(areas);
            return areas.Any(area => area.Intersects(bounds));
        }

        /// <summary>
        /// Groups the characters that stay (indexes into one text object's characters, in order) into words: a word ends
        /// at whitespace and at every removed character, so nothing kept moves to where removed text was.
        /// </summary>
        public static IReadOnlyList<(int Start, int End)> KeptWords(IReadOnlyList<char> chars, IReadOnlyList<bool> removed)
        {
            ArgumentNullException.ThrowIfNull(chars);
            ArgumentNullException.ThrowIfNull(removed);
            var words = new List<(int, int)>();
            var start = -1;
            for (var i = 0; i <= chars.Count; i++)
            {
                var keep = i < chars.Count && !removed[i] && !char.IsWhiteSpace(chars[i]);
                if (keep && start < 0)
                {
                    start = i;
                }
                else if (!keep && start >= 0)
                {
                    words.Add((start, i));
                    start = -1;
                }
            }

            return words;
        }

        private static double Overlap(PdfRect a, PdfRect b)
        {
            var width = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
            var height = Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom);
            return width > 0 && height > 0 ? width * height : 0;
        }
    }
}
