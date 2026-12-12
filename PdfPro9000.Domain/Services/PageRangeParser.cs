using System.Globalization;
using System.Text;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Parses page ranges as people type them in print, extract and split dialogs: "1-3, 5, 8-", "all", "odd", "even".
    /// Page numbers are one-based in text and zero-based in results.
    /// </summary>
    public static class PageRangeParser
    {
        /// <summary>
        /// Parses <paramref name="text"/> into sorted, distinct zero-based page indices.
        /// </summary>
        /// <returns>True on success; otherwise <paramref name="error"/> says what is wrong.</returns>
        public static bool TryParse(string? text, int pageCount, out IReadOnlyList<int> pages, out string error)
        {
            pages = Array.Empty<int>();
            error = string.Empty;
            if (pageCount <= 0)
            {
                error = "The document has no pages.";
                return false;
            }

            var trimmed = text?.Trim() ?? string.Empty;
            if (trimmed.Length == 0 || trimmed.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                pages = Enumerable.Range(0, pageCount).ToArray();
                return true;
            }

            if (trimmed.Equals("odd", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("even", StringComparison.OrdinalIgnoreCase))
            {
                var start = trimmed.Equals("odd", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                pages = Enumerable.Range(0, pageCount).Where(i => i % 2 == start).ToArray();
                return true;
            }

            var result = new SortedSet<int>();
            foreach (var part in trimmed.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!TryParsePart(part, pageCount, result, out error))
                {
                    return false;
                }
            }

            if (result.Count == 0)
            {
                error = "Enter at least one page.";
                return false;
            }

            pages = result.ToArray();
            return true;
        }

        /// <summary>
        /// Formats zero-based indices as compact one-based ranges, such as "1-3, 5".
        /// </summary>
        public static string Format(IEnumerable<int> pages)
        {
            var sorted = pages.Distinct().OrderBy(p => p).ToList();
            var text = new StringBuilder();
            var i = 0;
            while (i < sorted.Count)
            {
                var j = i;
                while (j + 1 < sorted.Count && sorted[j + 1] == sorted[j] + 1)
                {
                    j++;
                }

                if (text.Length > 0)
                {
                    text.Append(", ");
                }

                text.Append(sorted[i] + 1);
                if (j > i)
                {
                    text.Append('-').Append(sorted[j] + 1);
                }

                i = j + 1;
            }

            return text.ToString();
        }

        private static bool TryParsePart(string part, int pageCount, SortedSet<int> result, out string error)
        {
            error = string.Empty;
            var dash = part.IndexOf('-');
            int first;
            int last;
            if (dash < 0)
            {
                if (!TryPage(part, out first))
                {
                    error = $"\"{part}\" isn't a page number.";
                    return false;
                }

                last = first;
            }
            else
            {
                var from = part[..dash].Trim();
                var to = part[(dash + 1)..].Trim();
                // "-5" means from the first page and "8-" means to the last page.
                first = 1;
                last = pageCount;
                if ((from.Length > 0 && !TryPage(from, out first)) || (to.Length > 0 && !TryPage(to, out last)))
                {
                    error = $"\"{part}\" isn't a page range.";
                    return false;
                }
            }

            if (first < 1 || last < 1 || first > pageCount || last > pageCount)
            {
                error = $"Pages must be between 1 and {pageCount}.";
                return false;
            }

            if (first > last)
            {
                error = $"\"{part}\" runs backwards.";
                return false;
            }

            for (var p = first; p <= last; p++)
            {
                result.Add(p - 1);
            }

            return true;
        }

        private static bool TryPage(string text, out int page) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out page);
    }
}
