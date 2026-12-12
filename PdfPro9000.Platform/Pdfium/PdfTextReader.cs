using PdfPro9000.Domain.Models;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Reads the text layer of pages, with a box for each character, for selection, copy and search.
    /// </summary>
    public sealed class PdfTextReader
    {
        private readonly PdfiumDocument _document;

        /// <param name="document">The open document to read.</param>
        public PdfTextReader(PdfiumDocument document)
        {
            _document = document;
        }

        /// <summary>
        /// A page's characters, each with its box in PDF points (an empty box for line breaks). Empty when the page has no
        /// text layer.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        public Task<PageText> GetPageTextAsync(int pageIndex) => _document.Thread.InvokeAsync(() => Read(pageIndex));

        /// <summary>
        /// The whole document's text, pages separated by blank lines, for File &gt; Export &gt; Text.
        /// </summary>
        public Task<string> GetAllTextAsync() => _document.Thread.InvokeAsync(() =>
            string.Join(Environment.NewLine + Environment.NewLine, Enumerable.Range(0, _document.PageCount).Select(i => Read(i).Text.Replace("\r\n", Environment.NewLine))));

        private PageText Read(int pageIndex)
        {
            var textPage = PdfiumNative.FPDFText_LoadPage(_document.GetPage(pageIndex));
            if (textPage == IntPtr.Zero)
            {
                return PageText.Empty(pageIndex);
            }

            try
            {
                var count = PdfiumNative.FPDFText_CountChars(textPage);
                var chars = new TextChar[Math.Max(0, count)];
                for (var i = 0; i < count; i++)
                {
                    var code = PdfiumNative.FPDFText_GetUnicode(textPage, i);
                    // Characters outside the BMP are rare in PDFs; show them as the replacement character.
                    var value = code is > 0 and <= 0xFFFF ? (char)code : '\uFFFD';
                    var box = PdfiumNative.FPDFText_GetLooseCharBox(textPage, i, out var rect) != 0 && value != '\r' && value != '\n'
                        ? new PdfRect(rect.Left, rect.Bottom, rect.Right, rect.Top)
                        : default;
                    chars[i] = new TextChar(value, box);
                }

                return new PageText(pageIndex, chars);
            }
            finally
            {
                PdfiumNative.FPDFText_ClosePage(textPage);
            }
        }
    }
}
