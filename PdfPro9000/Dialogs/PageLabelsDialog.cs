using Avalonia.Controls;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// Asks for a run of pages and how to label them (style, prefix, first number), like the page-label dialogs of other PDF editors.
    /// </summary>
    public static class PageLabelsDialog
    {
        private static readonly IReadOnlyList<(PageLabelStyle Value, string Text)> Styles = new[]
        {
            (PageLabelStyle.Decimal, "1, 2, 3"),
            (PageLabelStyle.LowerRoman, "i, ii, iii"),
            (PageLabelStyle.UpperRoman, "I, II, III"),
            (PageLabelStyle.LowerLetters, "a, b, c"),
            (PageLabelStyle.UpperLetters, "A, B, C"),
            (PageLabelStyle.None, "None (prefix only)"),
        };

        /// <summary>
        /// Shows the dialog. Returns the document's new label ranges, or null when canceled.
        /// </summary>
        /// <param name="owner">The window to center on.</param>
        /// <param name="ranges">The document's current page labels.</param>
        /// <param name="pageCount">Pages in the document.</param>
        /// <param name="selected">The pages to start with, zero-based.</param>
        public static async Task<IReadOnlyList<PageLabelRange>?> ShowAsync(Window? owner, IReadOnlyList<PageLabelRange> ranges, int pageCount, IReadOnlyList<int> selected)
        {
            var first = selected.Count > 0 ? selected.Min() : 0;
            var current = PageLabelFormatter.RangeFor(ranges, first);
            var dialog = new FormDialog(owner, "Page labels", "Apply");
            dialog.AddNote("Page labels are the numbers shown for pages, such as i, ii, iii for front matter. The pages after the ones you choose keep their labels.");
            var pages = dialog.AddPageRange("Pages", pageCount, selected.Count > 0 ? PageRangeParser.Format(selected) : "all");
            var style = dialog.AddChoice("Style", Styles, current?.Style ?? PageLabelStyle.Decimal);
            var prefix = dialog.AddText("Prefix", current?.Prefix ?? string.Empty, hint: "Optional, such as A- for A-1, A-2");
            var start = dialog.AddNumber("Start at", 1, 1, 99999);
            dialog.Validate = () =>
            {
                var chosen = pages();
                if (chosen.Count == 0)
                {
                    return "Choose the pages to label.";
                }

                return IsContiguous(chosen) ? null : "Choose one run of pages, such as 1-4. Label other runs separately.";
            };

            if (!await dialog.ShowAsync())
            {
                return null;
            }

            var run = pages();
            var label = new PageLabelRange(0, style(), prefix.Text ?? string.Empty, (int)Math.Round(start(), MidpointRounding.AwayFromZero));
            return PageLabelPlanner.Apply(ranges, pageCount, run.Min(), run.Max(), label);
        }

        private static bool IsContiguous(IReadOnlyList<int> pages)
        {
            var sorted = pages.Distinct().Order().ToArray();
            return sorted[^1] - sorted[0] + 1 == sorted.Length;
        }
    }
}
