using System.Text;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Joins a page's text objects into lines a person would edit. Programs that write PDFs often split one line into
    /// many objects (a word, or even a letter, each), so editing one object alone would be useless.
    /// </summary>
    public static class TextLineGrouper
    {
        /// <param name="pageIndex">The page the objects are on.</param>
        /// <param name="objects">The page's text objects in content order.</param>
        public static IReadOnlyList<ContentItem> Group(int pageIndex, IReadOnlyList<PageTextObject> objects)
        {
            ArgumentNullException.ThrowIfNull(objects);
            var items = new List<ContentItem>();
            var run = new List<PageTextObject>();
            foreach (var current in objects.Where(o => o.Text.Trim().Length > 0 && !o.Bounds.IsEmpty))
            {
                if (run.Count > 0 && !Continues(run, current))
                {
                    items.Add(ToItem(pageIndex, run));
                    run.Clear();
                }

                run.Add(current);
            }

            if (run.Count > 0)
            {
                items.Add(ToItem(pageIndex, run));
            }

            return items;
        }

        /// <summary>
        /// Whether the object carries on the line: on the same baseline, about the same size, and starting where the
        /// line ends (allowing for a word space).
        /// </summary>
        private static bool Continues(List<PageTextObject> run, PageTextObject next)
        {
            var last = run[^1];
            if (!last.Upright || !next.Upright)
            {
                return false;
            }

            var size = Math.Max(last.FontSize, 1);
            var ratio = next.FontSize / size;
            var gap = next.Bounds.Left - last.Bounds.Right;
            return Math.Abs(next.Origin.Y - last.Origin.Y) <= size * 0.25
                && ratio is >= 0.8 and <= 1.25
                && gap >= -size * 0.3
                && gap <= size * 1.2;
        }

        private static ContentItem ToItem(int pageIndex, List<PageTextObject> run)
        {
            var text = new StringBuilder(run[0].Text);
            var bounds = run[0].Bounds;
            for (var i = 1; i < run.Count; i++)
            {
                var gap = run[i].Bounds.Left - run[i - 1].Bounds.Right;
                var spaced = text.Length > 0 && char.IsWhiteSpace(text[^1]) || run[i].Text.Length > 0 && char.IsWhiteSpace(run[i].Text[0]);
                if (!spaced && gap > run[i].FontSize * 0.2)
                {
                    text.Append(' ');
                }

                text.Append(run[i].Text);
                bounds = PageWords.Union(bounds, run[i].Bounds);
            }

            return new ContentItem(pageIndex, ContentItemKind.Text, run.Select(o => o.Index).ToArray(), bounds, text.ToString().Trim());
        }
    }
}
