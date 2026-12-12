using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Compares the words of two documents and describes each difference, with where it is in the newer document.
    /// Large documents with many differences are compared page by page, which is cheaper and nearly as good.
    /// </summary>
    public static class DocumentComparer
    {
        /// <summary>The most edits a whole-document comparison may need before it is done page by page.</summary>
        public const int MaxDocumentEdits = 3000;

        /// <summary>The most edits within one page.</summary>
        public const int MaxPageEdits = 3000;

        /// <summary>Changes longer than this many characters are shortened in descriptions.</summary>
        private const int MaxQuote = 200;

        /// <summary>The text differences between two documents, given the text of each page in order.</summary>
        public static IReadOnlyList<ComparisonChange> CompareText(IReadOnlyList<PageText> older, IReadOnlyList<PageText> newer)
        {
            ArgumentNullException.ThrowIfNull(older);
            ArgumentNullException.ThrowIfNull(newer);
            var olderWords = older.SelectMany(TextTokenizer.Words).ToList();
            var newerWords = newer.SelectMany(TextTokenizer.Words).ToList();
            var ops = SequenceDiff.Diff(olderWords, newerWords, WordComparer.Instance, MaxDocumentEdits);
            if (ops is not null)
            {
                return Describe(ops, olderWords, newerWords, newer);
            }

            var changes = new List<ComparisonChange>();
            for (var page = 0; page < Math.Max(older.Count, newer.Count); page++)
            {
                var a = page < older.Count ? TextTokenizer.Words(older[page]) : Array.Empty<TextToken>();
                var b = page < newer.Count ? TextTokenizer.Words(newer[page]) : Array.Empty<TextToken>();
                var pageOps = SequenceDiff.Diff(a, b, WordComparer.Instance, MaxPageEdits)
                    ?? new[] { new DiffOperation(DiffKind.Delete, 0, a.Count, 0, 0), new DiffOperation(DiffKind.Insert, a.Count, a.Count, 0, b.Count) };
                changes.AddRange(Describe(pageOps, a, b, newer));
            }

            return changes;
        }

        /// <summary>
        /// For each page of the newer document, the page of the older one sharing most of its words, or -1. Pages
        /// without text fall back to the same position when both documents have as many pages.
        /// </summary>
        public static IReadOnlyList<int> MatchPages(IReadOnlyList<PageText> older, IReadOnlyList<PageText> newer)
        {
            ArgumentNullException.ThrowIfNull(older);
            ArgumentNullException.ThrowIfNull(newer);
            var olderWords = older.SelectMany(TextTokenizer.Words).ToList();
            var newerWords = newer.SelectMany(TextTokenizer.Words).ToList();
            var votes = new Dictionary<(int Newer, int Older), int>();
            var ops = SequenceDiff.Diff(olderWords, newerWords, WordComparer.Instance, MaxDocumentEdits);
            if (ops is not null)
            {
                foreach (var op in ops.Where(op => op.Kind == DiffKind.Equal))
                {
                    for (var i = 0; i < op.AEnd - op.AStart; i++)
                    {
                        var key = (newerWords[op.BStart + i].PageIndex, olderWords[op.AStart + i].PageIndex);
                        votes[key] = votes.GetValueOrDefault(key) + 1;
                    }
                }
            }

            var result = new int[newer.Count];
            for (var page = 0; page < newer.Count; page++)
            {
                var best = votes.Where(entry => entry.Key.Newer == page).OrderByDescending(entry => entry.Value).Select(entry => entry.Key.Older).DefaultIfEmpty(-1).First();
                result[page] = best >= 0 ? best : older.Count == newer.Count ? page : -1;
            }

            return result;
        }

        private static List<ComparisonChange> Describe(IReadOnlyList<DiffOperation> ops, IReadOnlyList<TextToken> older, IReadOnlyList<TextToken> newer, IReadOnlyList<PageText> newerPages)
        {
            var changes = new List<ComparisonChange>();
            for (var i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                if (op.Kind == DiffKind.Equal)
                {
                    continue;
                }

                // A deletion next to an insertion is one change: the words were replaced.
                var deleted = op.Kind == DiffKind.Delete ? op : (DiffOperation?)null;
                var inserted = op.Kind == DiffKind.Insert ? op : (DiffOperation?)null;
                if (i + 1 < ops.Count && ops[i + 1].Kind != DiffKind.Equal && ops[i + 1].Kind != op.Kind)
                {
                    i++;
                    deleted ??= ops[i];
                    inserted ??= ops[i];
                }

                var oldText = deleted is { } d ? Quote(older, d.AStart, d.AEnd) : string.Empty;
                var newText = inserted is { } n ? Quote(newer, n.BStart, n.BEnd) : string.Empty;
                var oldPage = deleted is { } del && del.AEnd > del.AStart ? older[del.AStart].PageIndex : -1;
                if (inserted is { } ins)
                {
                    changes.Add(new ComparisonChange(deleted is null ? ChangeKind.Added : ChangeKind.Changed, oldText, newText, Areas(newer, ins.BStart, ins.BEnd, newerPages), oldPage));
                }
                else if (deleted is { } gone)
                {
                    changes.Add(new ComparisonChange(ChangeKind.Deleted, oldText, string.Empty, DeletedAt(newer, gone.BStart, newerPages), oldPage));
                }
            }

            return changes;
        }

        /// <summary>The line areas covering words <c>[start, end)</c>, page by page.</summary>
        private static List<PageArea> Areas(IReadOnlyList<TextToken> words, int start, int end, IReadOnlyList<PageText> pages)
        {
            var areas = new List<PageArea>();
            foreach (var run in words.Skip(start).Take(end - start).GroupBy(word => word.PageIndex))
            {
                var page = pages.FirstOrDefault(p => p.PageIndex == run.Key);
                if (page is null)
                {
                    continue;
                }

                areas.AddRange(TextGeometry.LineRects(page, run.First().Start, run.Last().End).Select(rect => new PageArea(run.Key, rect)));
            }

            return areas;
        }

        /// <summary>A thin area where deleted words were: just before the next newer word, or after the previous one.</summary>
        private static List<PageArea> DeletedAt(IReadOnlyList<TextToken> words, int at, IReadOnlyList<PageText> pages)
        {
            var (word, before) = at < words.Count ? (words[at], true) : at > 0 ? (words[at - 1], false) : default;
            var page = word.Text is null ? null : pages.FirstOrDefault(p => p.PageIndex == word.PageIndex);
            if (page is null || TextGeometry.LineRects(page, word.Start, word.End) is not { Count: > 0 } rects)
            {
                return new List<PageArea>();
            }

            var box = before ? rects[0] : rects[^1];
            var x = before ? box.Left : box.Right;
            return new List<PageArea> { new(word.PageIndex, new PdfRect(x - 1, box.Bottom, x + 1, box.Top)) };
        }

        private static string Quote(IReadOnlyList<TextToken> words, int start, int end)
        {
            var text = string.Join(' ', words.Skip(start).Take(end - start).Select(word => word.Text));
            return text.Length <= MaxQuote ? text : text[..MaxQuote] + "…";
        }
    }
}
