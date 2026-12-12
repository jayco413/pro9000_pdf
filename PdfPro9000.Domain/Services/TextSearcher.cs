using System.Text;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Finds text on a page. Runs of whitespace (including line breaks) match any whitespace, so a phrase that wraps
    /// onto the next line is still found.
    /// </summary>
    public static class TextSearcher
    {
        /// <summary>Every occurrence of <paramref name="query"/> on the page, in order, without overlaps. An empty query finds nothing.</summary>
        public static IReadOnlyList<SearchHit> Find(PageText text, string query, SearchOptions options)
        {
            var needle = Collapse(query.Trim(), out _);
            if (needle.Length == 0)
            {
                return Array.Empty<SearchHit>();
            }

            var haystack = Collapse(text.Text, out var map);
            var comparison = options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            var hits = new List<SearchHit>();
            var from = 0;
            while (from <= haystack.Length - needle.Length)
            {
                var at = haystack.IndexOf(needle, from, comparison);
                if (at < 0)
                {
                    break;
                }

                var endAt = at + needle.Length;
                if (!options.WholeWords || IsWordBoundary(haystack, at, endAt))
                {
                    var start = map[at];
                    var end = map[endAt - 1] + 1;
                    hits.Add(new SearchHit(new TextRange(text.PageIndex, start, end), TextGeometry.LineRects(text, start, end)));
                    from = endAt;
                }
                else
                {
                    from = at + 1;
                }
            }

            return hits;
        }

        /// <summary>
        /// Collapses whitespace runs to one space and records, for each output character, its index in the input.
        /// </summary>
        private static string Collapse(string input, out List<int> map)
        {
            var output = new StringBuilder(input.Length);
            map = new List<int>(input.Length);
            var inSpace = false;
            for (var i = 0; i < input.Length; i++)
            {
                var c = input[i];
                // PDFium reports soft hyphens and zero-width characters at line ends; they never match a query.
                if (c == '\u00AD' || c == '\u200B' || c == '\uFFFE' || c == '\u0002')
                {
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (!inSpace)
                    {
                        output.Append(' ');
                        map.Add(i);
                        inSpace = true;
                    }

                    continue;
                }

                inSpace = false;
                output.Append(c);
                map.Add(i);
            }

            return output.ToString();
        }

        private static bool IsWordBoundary(string text, int start, int end)
        {
            var before = start == 0 || !char.IsLetterOrDigit(text[start - 1]);
            var after = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            return before && after;
        }
    }
}
