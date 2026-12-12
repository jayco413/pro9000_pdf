namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Creates new PDFs: Combine Files and Create PDF from images.
    /// </summary>
    public static class PdfDocumentBuilder
    {
        /// <summary>
        /// Combines PDFs, in order, into one new PDF.
        /// </summary>
        public static Task<byte[]> MergeAsync(IReadOnlyList<(byte[] Bytes, string? Password)> sources, PdfiumThread? thread = null) =>
            (thread ?? PdfiumThread.Shared).InvokeAsync(() =>
            {
                if (sources.Count == 0)
                {
                    throw new PdfOperationException("Choose at least one file to combine.");
                }

                using var target = NativeDocument.CreateEmpty();
                foreach (var (bytes, password) in sources)
                {
                    using var source = NativeDocument.Load(bytes, password);
                    var pages = Enumerable.Range(0, source.PageCount).ToArray();
                    if (PdfiumNative.FPDF_ImportPagesByIndex(target.Handle, source.Handle, pages, (uint)pages.Length, target.PageCount) == 0)
                    {
                        throw new PdfOperationException("One of the files couldn't be combined.");
                    }
                }

                return PdfFileWriter.Save(target.Handle, PdfiumNative.SaveNoIncremental);
            });

        /// <summary>
        /// Creates a PDF with one page per image, each page the image's printed size.
        /// </summary>
        public static Task<byte[]> FromImagesAsync(IReadOnlyList<PageImage> images, PdfiumThread? thread = null) =>
            (thread ?? PdfiumThread.Shared).InvokeAsync(() =>
            {
                if (images.Count == 0)
                {
                    throw new PdfOperationException("Choose at least one image.");
                }

                using var target = NativeDocument.CreateEmpty();
                for (var i = 0; i < images.Count; i++)
                {
                    var image = images[i];
                    var width = image.Image.Width * 72.0 / (image.DpiX > 0 ? image.DpiX : 96);
                    var height = image.Image.Height * 72.0 / (image.DpiY > 0 ? image.DpiY : 96);
                    var page = PdfiumNative.FPDFPage_New(target.Handle, i, width, height);
                    if (page == IntPtr.Zero)
                    {
                        throw new PdfOperationException("A page couldn't be created for one of the images.");
                    }

                    try
                    {
                        PdfContentWriter.InsertImage(target.Handle, page, image.Image, new FsMatrix { A = (float)width, D = (float)height });
                        PdfiumNative.FPDFPage_GenerateContent(page);
                    }
                    finally
                    {
                        PdfiumNative.FPDF_ClosePage(page);
                    }
                }

                return PdfFileWriter.Save(target.Handle, PdfiumNative.SaveNoIncremental);
            });

        /// <summary>
        /// Creates a PDF of blank pages, each <paramref name="width"/> by <paramref name="height"/> points.
        /// </summary>
        public static Task<byte[]> BlankAsync(int pageCount, double width, double height, PdfiumThread? thread = null) =>
            (thread ?? PdfiumThread.Shared).InvokeAsync(() =>
            {
                if (pageCount < 1 || width <= 0 || height <= 0)
                {
                    throw new PdfOperationException("A blank PDF needs at least one page with a positive size.");
                }

                using var target = NativeDocument.CreateEmpty();
                for (var i = 0; i < pageCount; i++)
                {
                    var page = PdfiumNative.FPDFPage_New(target.Handle, i, width, height);
                    if (page == IntPtr.Zero)
                    {
                        throw new PdfOperationException("A blank page couldn't be created.");
                    }

                    PdfiumNative.FPDF_ClosePage(page);
                }

                return PdfFileWriter.Save(target.Handle, PdfiumNative.SaveNoIncremental);
            });
    }
}
