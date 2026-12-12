namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Plans how Split Document divides pages into separate files.
    /// </summary>
    public static class SplitPlanner
    {
        /// <summary>
        /// Groups of <paramref name="pagesPerFile"/> consecutive pages; the last group may be shorter.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<int>> EveryNPages(int pageCount, int pagesPerFile)
        {
            if (pageCount <= 0)
            {
                return Array.Empty<IReadOnlyList<int>>();
            }

            var size = Math.Max(1, pagesPerFile);
            var groups = new List<IReadOnlyList<int>>();
            for (var start = 0; start < pageCount; start += size)
            {
                groups.Add(Enumerable.Range(start, Math.Min(size, pageCount - start)).ToArray());
            }

            return groups;
        }

        /// <summary>
        /// One group per comma-separated range, keeping the order typed: "1-3, 4-6, 7-" gives three files.
        /// </summary>
        public static bool TryByRanges(string text, int pageCount, out IReadOnlyList<IReadOnlyList<int>> groups, out string error)
        {
            var result = new List<IReadOnlyList<int>>();
            groups = result;
            error = string.Empty;
            var parts = (text ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0)
            {
                error = "Enter at least one page range.";
                return false;
            }

            foreach (var part in parts)
            {
                if (!PageRangeParser.TryParse(part, pageCount, out var pages, out error))
                {
                    return false;
                }

                result.Add(pages);
            }

            return true;
        }
    }
}
