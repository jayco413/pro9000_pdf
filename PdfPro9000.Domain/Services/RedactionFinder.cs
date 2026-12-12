using System.Text.RegularExpressions;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Finds what search-and-redact should mark on a page: every occurrence of the typed terms, and text matching the
    /// chosen patterns (email addresses, phone numbers, Social Security numbers, card numbers).
    /// </summary>
    public static partial class RedactionFinder
    {
        /// <summary>Finds the terms and patterns on one page, in page order. Overlapping hits are merged so text is marked once.</summary>
        public static IReadOnlyList<SearchHit> Find(PageText text, IEnumerable<string> terms, RedactionPattern patterns, SearchOptions options)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(terms);
            var hits = new List<SearchHit>();
            foreach (var term in terms.Where(term => !string.IsNullOrWhiteSpace(term)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                hits.AddRange(TextSearcher.Find(text, term, options));
            }

            foreach (var (pattern, regex) in Patterns)
            {
                if (!patterns.HasFlag(pattern))
                {
                    continue;
                }

                foreach (Match match in regex.Matches(text.Text))
                {
                    if (pattern == RedactionPattern.CardNumbers && !PassesLuhn(match.Value))
                    {
                        continue;
                    }

                    var range = new TextRange(text.PageIndex, match.Index, match.Index + match.Length);
                    hits.Add(new SearchHit(range, TextGeometry.LineRects(text, range.Start, range.End)));
                }
            }

            // Overlapping hits (a term inside an email address) would mark the same text twice.
            return hits
                .OrderBy(hit => hit.Range.Start)
                .ThenByDescending(hit => hit.Range.Length)
                .Aggregate(new List<SearchHit>(), (kept, hit) =>
                {
                    if (kept.Count == 0 || hit.Range.Start >= kept[^1].Range.End)
                    {
                        kept.Add(hit);
                    }
                    else if (hit.Range.End > kept[^1].Range.End)
                    {
                        var last = kept[^1];
                        var merged = new TextRange(text.PageIndex, last.Range.Start, hit.Range.End);
                        kept[^1] = new SearchHit(merged, TextGeometry.LineRects(text, merged.Start, merged.End));
                    }

                    return kept;
                });
        }

        /// <summary>The Luhn checksum that every payment card number satisfies, which rules out most other long numbers.</summary>
        public static bool PassesLuhn(string candidate)
        {
            ArgumentNullException.ThrowIfNull(candidate);
            var digits = candidate.Where(char.IsAsciiDigit).Select(c => c - '0').ToArray();
            if (digits.Length is < 13 or > 19)
            {
                return false;
            }

            var sum = 0;
            for (var i = 0; i < digits.Length; i++)
            {
                var digit = digits[digits.Length - 1 - i];
                if (i % 2 == 1)
                {
                    digit *= 2;
                    digit -= digit > 9 ? 9 : 0;
                }

                sum += digit;
            }

            return sum % 10 == 0;
        }

        private static readonly (RedactionPattern Pattern, Regex Regex)[] Patterns =
        {
            (RedactionPattern.EmailAddresses, Email()),
            (RedactionPattern.PhoneNumbers, Phone()),
            (RedactionPattern.SocialSecurityNumbers, SocialSecurity()),
            (RedactionPattern.CardNumbers, Card()),
        };

        [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant)]
        private static partial Regex Email();

        // North American numbers, with or without +1, parentheses, dots, dashes or spaces.
        [GeneratedRegex(@"(?<![\w])(?:\+?1[\s.\-]?)?(?:\(\d{3}\)|\d{3})[\s.\-]?\d{3}[\s.\-]\d{4}(?![\w])", RegexOptions.CultureInvariant)]
        private static partial Regex Phone();

        [GeneratedRegex(@"(?<![\w\-])(?!000|666|9\d\d)\d{3}-(?!00)\d{2}-(?!0000)\d{4}(?![\w\-])", RegexOptions.CultureInvariant)]
        private static partial Regex SocialSecurity();

        [GeneratedRegex(@"(?<![\w])\d(?:[ \-]?\d){12,18}(?![\w])", RegexOptions.CultureInvariant)]
        private static partial Regex Card();
    }
}
