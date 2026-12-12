using System.Runtime.InteropServices;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Thumbnailer
{
    /// <summary>
    /// Renders the first page of a PDF with PDFium onto white. The program renders one file and exits, so there is no
    /// locking; PDFium is set up once per run.
    /// </summary>
    internal static class FirstPageRenderer
    {
        /// <summary>
        /// Renders page 1 so its longer side is <paramref name="maxSize"/> pixels.
        /// </summary>
        /// <returns>Top-down BGRX pixels and their size, or null when PDFium can't open the file (damaged, not a PDF,
        /// or needs a password).</returns>
        public static (byte[] Pixels, int Width, int Height)? Render(byte[] pdf, int maxSize)
        {
            NativeMethods.FPDF_InitLibrary();
            var handle = GCHandle.Alloc(pdf, GCHandleType.Pinned);
            var document = IntPtr.Zero;
            var page = IntPtr.Zero;
            try
            {
                document = NativeMethods.FPDF_LoadMemDocument64(handle.AddrOfPinnedObject(), (nuint)pdf.Length, IntPtr.Zero);
                if (document == IntPtr.Zero || NativeMethods.FPDF_GetPageCount(document) < 1)
                {
                    return null;
                }

                page = NativeMethods.FPDF_LoadPage(document, 0);
                if (page == IntPtr.Zero)
                {
                    return null;
                }

                // PDFium reports the size as displayed, with the page's rotation applied.
                var (width, height) = ThumbnailSizer.Fit(NativeMethods.FPDF_GetPageWidthF(page), NativeMethods.FPDF_GetPageHeightF(page), maxSize);
                var pixels = new byte[width * height * 4];
                return DrawPage(page, pixels, width, height) ? (pixels, width, height) : null;
            }
            finally
            {
                if (page != IntPtr.Zero)
                {
                    NativeMethods.FPDF_ClosePage(page);
                }

                if (document != IntPtr.Zero)
                {
                    NativeMethods.FPDF_CloseDocument(document);
                }

                handle.Free();
            }
        }

        private static bool DrawPage(IntPtr page, byte[] pixels, int width, int height)
        {
            var buffer = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            var bitmap = IntPtr.Zero;
            try
            {
                bitmap = NativeMethods.FPDFBitmap_CreateEx(width, height, NativeMethods.BitmapBgrx, buffer.AddrOfPinnedObject(), width * 4);
                if (bitmap == IntPtr.Zero)
                {
                    return false;
                }

                NativeMethods.FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
                NativeMethods.FPDF_RenderPageBitmap(bitmap, page, 0, 0, width, height, 0, NativeMethods.RenderAnnotations);
                return true;
            }
            finally
            {
                if (bitmap != IntPtr.Zero)
                {
                    NativeMethods.FPDFBitmap_Destroy(bitmap);
                }

                buffer.Free();
            }
        }
    }
}
