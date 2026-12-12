using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Changes a document's page labels the way page-label dialogs in PDF editors usually do: a style applied to a run of pages,
    /// with the pages after the run keeping the labels they had.
    /// </summary>
    public static class PageLabelPlanner
    {
        /// <summary>
        /// Labels pages <paramref name="first"/> to <paramref name="last"/> (zero-based, inclusive) with
        /// <paramref name="label"/>'s style, prefix and first number, and returns the new ranges in page order.
        /// </summary>
        public static IReadOnlyList<PageLabelRange> Apply(IReadOnlyList<PageLabelRange> ranges, int pageCount, int first, int last, PageLabelRange label)
        {
            ArgumentNullException.ThrowIfNull(ranges);
            ArgumentNullException.ThrowIfNull(label);
            if (pageCount < 1 || first < 0 || last < first || last >= pageCount)
            {
                throw new ArgumentOutOfRangeException(nameof(first), "The pages must be within the document.");
            }

            var existing = Normalize(ranges, pageCount);
            var result = existing.Where(range => range.StartPage < first).ToList();

            // A document with labels must say how its first page is labeled; plain numbers are what it had before.
            if (first > 0 && result.Count == 0)
            {
                result.Add(new PageLabelRange(0, PageLabelStyle.Decimal));
            }

            result.Add(label with { StartPage = first, FirstNumber = Math.Max(1, label.FirstNumber) });

            var next = last + 1;
            if (next < pageCount)
            {
                // The page after the run carries on as it was labeled before.
                var before = PageLabelFormatter.RangeFor(existing, next);
                result.Add(before is null
                    ? new PageLabelRange(next, PageLabelStyle.Decimal, string.Empty, next + 1)
                    : before with { StartPage = next, FirstNumber = before.FirstNumber + (next - before.StartPage) });
                result.AddRange(existing.Where(range => range.StartPage > next));
            }

            return Normalize(result, pageCount);
        }

        /// <summary>
        /// Sorts ranges, drops those outside the document or starting on the same page as a later one, and merges a
        /// range into the one before it when it simply continues its numbering.
        /// </summary>
        public static IReadOnlyList<PageLabelRange> Normalize(IReadOnlyList<PageLabelRange> ranges, int pageCount)
        {
            ArgumentNullException.ThrowIfNull(ranges);
            var byStart = new SortedDictionary<int, PageLabelRange>();
            foreach (var range in ranges.Where(range => range.StartPage >= 0 && range.StartPage < pageCount))
            {
                byStart[range.StartPage] = range;
            }

            var result = new List<PageLabelRange>();
            foreach (var range in byStart.Values)
            {
                if (result.Count > 0)
                {
                    var previous = result[^1];
                    var continues = previous.Style == range.Style
                        && previous.Prefix == range.Prefix
                        && previous.FirstNumber + (range.StartPage - previous.StartPage) == range.FirstNumber;
                    if (continues)
                    {
                        continue;
                    }
                }

                result.Add(range);
            }

            return result;
        }

        /// <summary>
        /// Whether the ranges label every page with its plain page number, so the document needs no page labels.
        /// </summary>
        public static bool IsPlainNumbering(IReadOnlyList<PageLabelRange> ranges) =>
            ranges.Count == 0 || (ranges.Count == 1 && ranges[0] is { StartPage: 0, Style: PageLabelStyle.Decimal, Prefix: "", FirstNumber: 1 });
    }
}
