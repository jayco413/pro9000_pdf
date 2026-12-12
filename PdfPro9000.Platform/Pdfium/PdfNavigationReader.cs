using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Reads bookmarks, links and document information.
    /// </summary>
    public sealed class PdfNavigationReader
    {
        private const int MaxOutlineDepth = 32;
        private readonly PdfiumDocument _document;

        /// <param name="document">The open document to read.</param>
        public PdfNavigationReader(PdfiumDocument document)
        {
            _document = document;
        }

        /// <summary>
        /// The bookmark tree. A bookmark whose target can't be resolved to a page has no page; nesting deeper than 32
        /// levels, and bookmarks that loop back on themselves in a damaged file, are left out.
        /// </summary>
        public Task<IReadOnlyList<OutlineItem>> GetOutlineAsync() => _document.Thread.InvokeAsync(() => ReadOutline(IntPtr.Zero, 0, new HashSet<IntPtr>()));

        /// <summary>
        /// Every page's label (such as "iv" or "A-3"), or an empty string for a page without one. All empty when the
        /// document has no page labels.
        /// </summary>
        public Task<IReadOnlyList<string>> GetPageLabelsAsync() => _document.Thread.InvokeAsync<IReadOnlyList<string>>(() =>
        {
            var labels = new string[_document.PageCount];
            for (var i = 0; i < labels.Length; i++)
            {
                labels[i] = NativeText.Utf16((buffer, length) => PdfiumNative.FPDF_GetPageLabel(_document.Handle, i, buffer, length));
            }

            return labels;
        });

        /// <summary>
        /// The links on a page that go somewhere: to a page in this document or to a web address. Links with any other
        /// action are left out.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        public Task<IReadOnlyList<PageLink>> GetLinksAsync(int pageIndex) => _document.Thread.InvokeAsync<IReadOnlyList<PageLink>>(() =>
        {
            var links = new List<PageLink>();
            var page = _document.GetPage(pageIndex);
            var position = 0;
            while (PdfiumNative.FPDFLink_Enumerate(page, ref position, out var link) != 0)
            {
                if (PdfiumNative.FPDFLink_GetAnnotRect(link, out var r) == 0)
                {
                    continue;
                }

                var rect = new PdfRect(r.Left, r.Bottom, r.Right, r.Top);
                var dest = PdfiumNative.FPDFLink_GetDest(_document.Handle, link);
                string? uri = null;
                if (dest == IntPtr.Zero)
                {
                    var action = PdfiumNative.FPDFLink_GetAction(link);
                    if (action != IntPtr.Zero)
                    {
                        var type = PdfiumNative.FPDFAction_GetType(action);
                        if (type == PdfiumNative.ActionGoTo)
                        {
                            dest = PdfiumNative.FPDFAction_GetDest(_document.Handle, action);
                        }
                        else if (type == PdfiumNative.ActionUri)
                        {
                            uri = NativeText.Ascii((buffer, length) => PdfiumNative.FPDFAction_GetURIPath(_document.Handle, action, buffer, length));
                        }
                    }
                }

                int? target = dest == IntPtr.Zero ? null : PdfiumNative.FPDFDest_GetDestPageIndex(_document.Handle, dest);
                if (target is < 0)
                {
                    target = null;
                }

                if (target is not null || !string.IsNullOrEmpty(uri))
                {
                    links.Add(new PageLink(rect, target, string.IsNullOrEmpty(uri) ? null : uri));
                }
            }

            return links;
        });

        /// <summary>The document information (title, author, dates and so on), PDF version, page count and whether it is encrypted or has a form.</summary>
        public Task<DocumentProperties> GetPropertiesAsync() => _document.Thread.InvokeAsync(() =>
        {
            string Meta(string tag) => NativeText.Utf16((buffer, length) => PdfiumNative.FPDF_GetMetaText(_document.Handle, tag, buffer, length));

            var version = PdfiumNative.FPDF_GetFileVersion(_document.Handle, out var v) != 0 ? $"{v / 10}.{v % 10}" : string.Empty;
            return new DocumentProperties
            {
                Title = Meta("Title"),
                Author = Meta("Author"),
                Subject = Meta("Subject"),
                Keywords = Meta("Keywords"),
                Creator = Meta("Creator"),
                Producer = Meta("Producer"),
                Created = PdfDateParser.Parse(Meta("CreationDate")),
                Modified = PdfDateParser.Parse(Meta("ModDate")),
                Version = version,
                PageCount = _document.PageCount,
                IsEncrypted = _document.IsEncrypted,
                HasForm = _document.HasForm,
            };
        });

        private IReadOnlyList<OutlineItem> ReadOutline(IntPtr parent, int depth, HashSet<IntPtr> seen)
        {
            var items = new List<OutlineItem>();
            if (depth > MaxOutlineDepth)
            {
                return items;
            }

            var bookmark = PdfiumNative.FPDFBookmark_GetFirstChild(_document.Handle, parent);
            // A damaged outline can link back on itself; the seen set stops an endless loop.
            while (bookmark != IntPtr.Zero && seen.Add(bookmark))
            {
                var current = bookmark;
                var title = NativeText.Utf16((buffer, length) => PdfiumNative.FPDFBookmark_GetTitle(current, buffer, length));
                var dest = PdfiumNative.FPDFBookmark_GetDest(_document.Handle, current);
                if (dest == IntPtr.Zero)
                {
                    var action = PdfiumNative.FPDFBookmark_GetAction(current);
                    if (action != IntPtr.Zero && PdfiumNative.FPDFAction_GetType(action) == PdfiumNative.ActionGoTo)
                    {
                        dest = PdfiumNative.FPDFAction_GetDest(_document.Handle, action);
                    }
                }

                int? page = dest == IntPtr.Zero ? null : PdfiumNative.FPDFDest_GetDestPageIndex(_document.Handle, dest);
                items.Add(new OutlineItem(title, page is >= 0 ? page : null, ReadOutline(current, depth + 1, seen)));
                bookmark = PdfiumNative.FPDFBookmark_GetNextSibling(_document.Handle, current);
            }

            return items;
        }
    }
}
