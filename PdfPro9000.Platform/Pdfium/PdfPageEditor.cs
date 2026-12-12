namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Organize Pages: rotate, delete, reorder, insert, extract and flatten.
    /// </summary>
    public sealed class PdfPageEditor
    {
        private readonly PdfiumDocument _document;

        /// <param name="document">The open document whose pages are changed.</param>
        public PdfPageEditor(PdfiumDocument document)
        {
            _document = document;
        }

        /// <summary>
        /// Rotates pages by quarter turns: 1 is 90 degrees clockwise, -1 is 90 degrees counter-clockwise.
        /// </summary>
        public Task RotateAsync(IReadOnlyList<int> pages, int quarterTurns) => _document.Thread.InvokeAsync(() =>
        {
            foreach (var index in pages.Distinct())
            {
                var page = _document.GetPage(index);
                var rotation = (((PdfiumNative.FPDFPage_GetRotation(page) + quarterTurns) % 4) + 4) % 4;
                PdfiumNative.FPDFPage_SetRotation(page, rotation);
            }
        });

        /// <summary>
        /// Deletes pages. Indexes outside the document are ignored.
        /// </summary>
        /// <param name="pages">Zero-based pages to delete.</param>
        /// <exception cref="PdfOperationException">The deletion would leave the document with no pages.</exception>
        public Task DeleteAsync(IReadOnlyList<int> pages) => _document.Thread.InvokeAsync(() =>
        {
            var distinct = pages.Distinct().Where(p => p >= 0 && p < _document.PageCount).OrderByDescending(p => p).ToList();
            if (distinct.Count >= _document.PageCount)
            {
                throw new PdfOperationException("A document must keep at least one page.");
            }

            _document.ReleasePages();
            foreach (var index in distinct)
            {
                PdfiumNative.FPDFPage_Delete(_document.Handle, index);
            }

            _document.RefreshPageCount();
        });

        /// <summary>
        /// Moves pages so the first of them ends up at <paramref name="destination"/>, keeping their order.
        /// </summary>
        public Task MoveAsync(IReadOnlyList<int> pages, int destination) => _document.Thread.InvokeAsync(() =>
        {
            var sorted = pages.Distinct().OrderBy(p => p).ToArray();
            if (sorted.Length == 0)
            {
                return;
            }

            _document.ReleasePages();
            var target = Math.Clamp(destination, 0, _document.PageCount - sorted.Length);
            if (PdfiumNative.FPDF_MovePages(_document.Handle, sorted, (uint)sorted.Length, target) == 0)
            {
                throw new PdfOperationException("The pages couldn't be moved.");
            }
        });

        /// <summary>
        /// Inserts a blank page at <paramref name="index"/>, sized in points.
        /// </summary>
        public Task InsertBlankAsync(int index, double width, double height) => _document.Thread.InvokeAsync(() =>
        {
            _document.ReleasePages();
            var page = PdfiumNative.FPDFPage_New(_document.Handle, Math.Clamp(index, 0, _document.PageCount), width, height);
            if (page == IntPtr.Zero)
            {
                throw new PdfOperationException("A blank page couldn't be added.");
            }

            PdfiumNative.FPDFPage_GenerateContent(page);
            PdfiumNative.FPDF_ClosePage(page);
            _document.RefreshPageCount();
        });

        /// <summary>
        /// Inserts pages from another PDF at <paramref name="index"/>.
        /// </summary>
        /// <param name="bytes">The other PDF.</param>
        /// <param name="password">Its password, if it has one.</param>
        /// <param name="sourcePages">Pages to take from it, or null for all of them.</param>
        /// <param name="index">Where to insert them in this document.</param>
        /// <returns>The number of pages inserted.</returns>
        public Task<int> InsertFromAsync(byte[] bytes, string? password, IReadOnlyList<int>? sourcePages, int index) => _document.Thread.InvokeAsync(() =>
        {
            using var source = NativeDocument.Load(bytes, password);
            var pages = (sourcePages ?? Enumerable.Range(0, source.PageCount).ToArray()).ToArray();
            _document.ReleasePages();
            if (PdfiumNative.FPDF_ImportPagesByIndex(_document.Handle, source.Handle, pages, (uint)pages.Length, Math.Clamp(index, 0, _document.PageCount)) == 0)
            {
                throw new PdfOperationException("The pages couldn't be inserted.");
            }

            _document.RefreshPageCount();
            return pages.Length;
        });

        /// <summary>
        /// Copies pages into a new PDF and returns its bytes. The open document is unchanged.
        /// </summary>
        public Task<byte[]> ExtractAsync(IReadOnlyList<int> pages) => _document.Thread.InvokeAsync(() =>
        {
            using var target = NativeDocument.CreateEmpty();
            var indices = pages.ToArray();
            if (PdfiumNative.FPDF_ImportPagesByIndex(target.Handle, _document.Handle, indices, (uint)indices.Length, 0) == 0)
            {
                throw new PdfOperationException("The pages couldn't be extracted.");
            }

            return PdfFileWriter.Save(target.Handle, PdfiumNative.SaveNoIncremental);
        });

        /// <summary>
        /// Turns comments, markup and form fields on the pages into ordinary page content that can't be edited.
        /// </summary>
        public Task FlattenAsync(IReadOnlyList<int> pages) => _document.Thread.InvokeAsync(() =>
        {
            foreach (var index in pages.Distinct())
            {
                // Flag 1 uses the print appearance, so the result matches what printing would give.
                PdfiumNative.FPDFPage_Flatten(_document.GetPage(index), 1);
            }

            // Flattening rewrites the page dictionaries; reload pages so the form layer forgets the old widgets.
            _document.ReleasePages();
        });
    }
}
