using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Writes bookmarks and reads and writes page labels with PDFsharp. Works on complete file bytes.
    /// </summary>
    /// <remarks>
    /// NOTE: rewriting the outline gives every bookmark a "show the whole page" destination. A bookmark with no page
    /// (one that opened a web address or ran a script) keeps its title but no longer does anything.
    /// </remarks>
    public static class PdfStructureEditor
    {
        private const string PageLabelsKey = "/PageLabels";

        /// <summary>
        /// Replaces the document's bookmarks with <paramref name="outline"/>.
        /// </summary>
        public static Task<byte[]> SetOutlineAsync(byte[] bytes, IReadOnlyList<OutlineItem> outline, string? password) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(outline);
            using var document = PdfSharpFiles.Open(bytes, password);
            document.Outlines.Clear();
            AddOutline(document, document.Outlines, outline);
            if (outline.Count == 0)
            {
                // An empty /Outlines dictionary makes some readers show an empty bookmarks pane; remove it.
                document.Internals.Catalog.Elements.Remove("/Outlines");
            }

            return PdfSharpFiles.Save(document);
        });

        /// <summary>
        /// Reads the document's page labels, in page order. Empty when the document has none.
        /// </summary>
        public static Task<IReadOnlyList<PageLabelRange>> GetPageLabelsAsync(byte[] bytes, string? password) => Task.Run<IReadOnlyList<PageLabelRange>>(() =>
        {
            using var document = PdfSharpFiles.Open(bytes, password);
            var root = document.Internals.Catalog.Elements.GetDictionary(PageLabelsKey);
            if (root is null)
            {
                return Array.Empty<PageLabelRange>();
            }

            var ranges = new List<PageLabelRange>();
            ReadNumberTree(root, ranges, depth: 0);
            return PageLabelPlanner.Normalize(ranges, document.PageCount);
        });

        /// <summary>
        /// Replaces the document's page labels. Plain page numbers remove them altogether.
        /// </summary>
        public static Task<byte[]> SetPageLabelsAsync(byte[] bytes, IReadOnlyList<PageLabelRange> ranges, string? password) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(ranges);
            using var document = PdfSharpFiles.Open(bytes, password);
            var normalized = PageLabelPlanner.Normalize(ranges, document.PageCount);
            if (PageLabelPlanner.IsPlainNumbering(normalized))
            {
                document.Internals.Catalog.Elements.Remove(PageLabelsKey);
                return PdfSharpFiles.Save(document);
            }

            if (normalized[0].StartPage != 0)
            {
                throw new PdfOperationException("Page labels must say how the first page is labeled.");
            }

            var numbers = new PdfArray(document);
            foreach (var range in normalized)
            {
                numbers.Elements.Add(new PdfInteger(range.StartPage));
                numbers.Elements.Add(ToDictionary(document, range));
            }

            var tree = new PdfDictionary(document);
            tree.Elements["/Nums"] = numbers;
            document.Internals.Catalog.Elements[PageLabelsKey] = tree;
            return PdfSharpFiles.Save(document);
        });

        private static void AddOutline(PdfDocument document, PdfOutlineCollection target, IReadOnlyList<OutlineItem> items)
        {
            foreach (var item in items)
            {
                var title = string.IsNullOrWhiteSpace(item.Title) ? "Untitled" : item.Title;
                var page = item.PageIndex is { } index && index >= 0 && index < document.PageCount ? document.Pages[index] : null;
                var outline = page is null ? target.Add(title, null!, false) : target.Add(title, page, false);
                AddOutline(document, outline.Outlines, item.Children);
            }
        }

        private static PdfDictionary ToDictionary(PdfDocument document, PageLabelRange range)
        {
            var label = new PdfDictionary(document);
            var style = range.Style switch
            {
                PageLabelStyle.Decimal => "/D",
                PageLabelStyle.UpperRoman => "/R",
                PageLabelStyle.LowerRoman => "/r",
                PageLabelStyle.UpperLetters => "/A",
                PageLabelStyle.LowerLetters => "/a",
                _ => null,
            };
            if (style is not null)
            {
                label.Elements["/S"] = new PdfName(style);
            }

            if (!string.IsNullOrEmpty(range.Prefix))
            {
                label.Elements["/P"] = new PdfString(range.Prefix, PdfStringEncoding.Unicode);
            }

            if (range.FirstNumber != 1)
            {
                label.Elements["/St"] = new PdfInteger(range.FirstNumber);
            }

            return label;
        }

        /// <summary>Reads a number tree's leaves (/Nums), following /Kids, into ranges.</summary>
        private static void ReadNumberTree(PdfDictionary node, List<PageLabelRange> ranges, int depth)
        {
            // Number trees are shallow; the limit only guards against a damaged file that loops back on itself.
            if (depth > 16)
            {
                return;
            }

            if (node.Elements.GetArray("/Nums") is { } numbers)
            {
                for (var i = 0; i + 1 < numbers.Elements.Count; i += 2)
                {
                    if (Deref(numbers.Elements[i + 1]) is PdfDictionary label)
                    {
                        ranges.Add(FromDictionary(numbers.Elements.GetInteger(i), label));
                    }
                }
            }

            if (node.Elements.GetArray("/Kids") is { } kids)
            {
                foreach (var kid in kids.Elements)
                {
                    if (Deref(kid) is PdfDictionary child)
                    {
                        ReadNumberTree(child, ranges, depth + 1);
                    }
                }
            }
        }

        private static PageLabelRange FromDictionary(int start, PdfDictionary label)
        {
            var style = label.Elements.GetName("/S") switch
            {
                "/D" => PageLabelStyle.Decimal,
                "/R" => PageLabelStyle.UpperRoman,
                "/r" => PageLabelStyle.LowerRoman,
                "/A" => PageLabelStyle.UpperLetters,
                "/a" => PageLabelStyle.LowerLetters,
                _ => PageLabelStyle.None,
            };
            var first = label.Elements.ContainsKey("/St") ? label.Elements.GetInteger("/St") : 1;
            return new PageLabelRange(start, style, label.Elements.GetString("/P") ?? string.Empty, Math.Max(1, first));
        }

        private static PdfItem? Deref(PdfItem? item) => item is PdfReference reference ? reference.Value : item;
    }
}
