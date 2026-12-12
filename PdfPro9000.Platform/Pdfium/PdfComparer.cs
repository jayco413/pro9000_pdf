using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Compares two PDFs: their words, and how matching pages look where the words are the same. The result can be
    /// written into a copy of the newer document as comments, one per difference, so the Comments pane lists them.
    /// </summary>
    public sealed class PdfComparer
    {
        /// <summary>Pages with more separate visual differences than this get one mark for the whole page.</summary>
        private const int MaxAreasPerPage = 25;

        private static readonly MarkupColor Added = new(76, 175, 80);
        private static readonly MarkupColor Changed = MarkupColor.Yellow;
        private static readonly MarkupColor Deleted = MarkupColor.Red;
        private static readonly MarkupColor Appearance = MarkupColor.Blue;
        private readonly IClock _clock;

        /// <param name="clock">Supplies the times written on the comments <see cref="MarkUpAsync"/> adds.</param>
        public PdfComparer(IClock clock)
        {
            _clock = clock;
        }

        /// <summary>
        /// Finds the differences between two versions of a document: added, changed and deleted words, then areas of
        /// matching pages that look different where the text doesn't explain it (a page with too many such areas, a new
        /// page or a page that changed size gets one mark for the whole page).
        /// </summary>
        /// <param name="older">The earlier version.</param>
        /// <param name="olderPassword">Its password, if it has one.</param>
        /// <param name="newer">The later version.</param>
        /// <param name="newerPassword">Its password, if it has one.</param>
        /// <param name="progress">Receives the fraction of the newer document's pages compared so far, from 0 to 1.</param>
        /// <returns>The differences, located on the newer document's pages.</returns>
        public static async Task<IReadOnlyList<ComparisonChange>> CompareAsync(byte[] older, string? olderPassword, byte[] newer, string? newerPassword, IProgress<double>? progress = null)
        {
            await using var a = await PdfiumDocument.OpenAsync(older, olderPassword);
            await using var b = await PdfiumDocument.OpenAsync(newer, newerPassword);
            var olderText = await ReadAllAsync(a);
            var newerText = await ReadAllAsync(b);
            var changes = DocumentComparer.CompareText(olderText, newerText).ToList();
            var matches = DocumentComparer.MatchPages(olderText, newerText);
            var olderPages = await a.GetPagesAsync();
            var newerPages = await b.GetPagesAsync();
            for (var page = 0; page < newerPages.Count; page++)
            {
                progress?.Report((page + 1) / (double)newerPages.Count);
                var match = matches[page];
                var info = newerPages[page];
                if (match < 0)
                {
                    // A page with nothing in common that has no text: there were no words to report it by.
                    if (newerText[page].Chars.Count == 0)
                    {
                        changes.Add(WholePage(info, "This page is new or entirely different."));
                    }

                    continue;
                }

                var before = olderPages[match];
                if (Math.Abs(before.DisplayWidth - info.DisplayWidth) > 1 || Math.Abs(before.DisplayHeight - info.DisplayHeight) > 1)
                {
                    changes.Add(WholePage(info, "The page size or orientation changed.", match));
                    continue;
                }

                var textAreas = changes.SelectMany(c => c.NewAreas).Where(area => area.PageIndex == page).Select(area => area.Rect.Inflate(3)).ToList();
                var areas = await LooksDifferentAsync(a, match, b, page, info);
                var unexplained = areas.Where(area => !textAreas.Any(text => text.Intersects(area))).ToList();
                if (unexplained.Count > MaxAreasPerPage)
                {
                    changes.Add(WholePage(info, "Much of this page looks different.", match));
                    continue;
                }

                changes.AddRange(unexplained.Select(area => new ComparisonChange(ChangeKind.Appearance, string.Empty, string.Empty, new[] { new PageArea(page, area) }, match)));
            }

            return changes;
        }

        /// <summary>A copy of the newer document with a comment marking each difference.</summary>
        public async Task<byte[]> MarkUpAsync(byte[] newer, string? password, IReadOnlyList<ComparisonChange> changes, string author)
        {
            ArgumentNullException.ThrowIfNull(changes);
            await using var document = await PdfiumDocument.OpenAsync(newer, password);
            var editor = new PdfAnnotationEditor(document, _clock);
            foreach (var change in changes)
            {
                foreach (var onPage in change.NewAreas.GroupBy(area => area.PageIndex))
                {
                    var rects = onPage.Select(area => area.Rect).ToList();
                    switch (change.Kind)
                    {
                        case ChangeKind.Added:
                            await editor.AddMarkupAsync(onPage.Key, MarkupKind.Highlight, rects, Added, author, $"Added: “{change.NewText}”");
                            break;
                        case ChangeKind.Changed:
                            await editor.AddMarkupAsync(onPage.Key, MarkupKind.Highlight, rects, Changed, author, $"Changed from “{change.OldText}” to “{change.NewText}”");
                            break;
                        case ChangeKind.Deleted:
                            await editor.AddNoteAsync(onPage.Key, new PdfPoint(rects[0].Left, rects[0].Top), $"Deleted: “{change.OldText}”", Deleted, author);
                            break;
                        case ChangeKind.Appearance:
                            await editor.AddShapeAsync(onPage.Key, ShapeKind.Rectangle, rects[0].Inflate(2), Appearance, 1.5, author, change.NewText.Length > 0 ? change.NewText : "Looks different");
                            break;
                    }
                }
            }

            return await document.SaveAsync();
        }

        private static async Task<IReadOnlyList<PageText>> ReadAllAsync(PdfiumDocument document)
        {
            var reader = new PdfTextReader(document);
            var pages = new List<PageText>();
            for (var i = 0; i < document.PageCount; i++)
            {
                pages.Add(await reader.GetPageTextAsync(i));
            }

            return pages;
        }

        /// <summary>Where the two pages look different, in the newer page's space (comments count, as they are seen).</summary>
        private static async Task<IReadOnlyList<PdfRect>> LooksDifferentAsync(PdfiumDocument older, int olderPage, PdfiumDocument newer, int newerPage, PageInfo info)
        {
            var (width, height) = PdfiumDocument.PixelSize(info, 1.0);
            var options = new RenderOptions(IncludeForms: true, ForPrinting: true);
            var a = await older.RenderAsync(olderPage, 1.0, new PixelRegion(0, 0, width, height), options);
            var b = await newer.RenderAsync(newerPage, 1.0, new PixelRegion(0, 0, width, height), options);
            if (a.Width != b.Width || a.Height != b.Height || a.Stride != b.Stride)
            {
                return new[] { new PdfRect(0, 0, info.DisplayWidth, info.DisplayHeight) };
            }

            return PixelDiff.ChangedAreas(a.Pixels, b.Pixels, a.Width, a.Height, a.Stride)
                .Select(area => PageTransform.ToPdf(info, area, 1.0))
                .ToList();
        }

        private static ComparisonChange WholePage(PageInfo info, string description, int olderPage = -1)
        {
            var area = PageTransform.ToPdf(info, new ViewRect(4, 4, info.DisplayWidth - 8, info.DisplayHeight - 8), 1.0);
            return new ComparisonChange(ChangeKind.Appearance, string.Empty, description, new[] { new PageArea(info.Index, area) }, olderPage);
        }
    }
}
