using System.Runtime.InteropServices;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// Renders the first page of a PDF with PDFium. PDFium isn't thread-safe and Explorer may ask for several
    /// thumbnails at once, so every call runs under one lock.
    /// </summary>
    internal static class PdfThumbnailRenderer
    {
        private static readonly object Gate = new();
        private static bool _initialized;

        /// <summary>
        /// Renders page 1 so its longer side is <paramref name="maxSize"/> pixels.
        /// </summary>
        /// <returns>The image, or null when the file isn't a PDF PDFium can open (damaged, or needs a password).</returns>
        public static ThumbnailImage? Render(byte[] pdf, int maxSize)
        {
            lock (Gate)
            {
                EnsureInitialized();
                var handle = GCHandle.Alloc(pdf, GCHandleType.Pinned);
                var document = IntPtr.Zero;
                var page = IntPtr.Zero;
                var bitmap = IntPtr.Zero;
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
                    var buffer = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                    try
                    {
                        bitmap = NativeMethods.FPDFBitmap_CreateEx(width, height, NativeMethods.BitmapBgrx, buffer.AddrOfPinnedObject(), width * 4);
                        if (bitmap == IntPtr.Zero)
                        {
                            return null;
                        }

                        NativeMethods.FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
                        NativeMethods.FPDF_RenderPageBitmap(bitmap, page, 0, 0, width, height, 0, NativeMethods.RenderAnnotations);
                    }
                    finally
                    {
                        buffer.Free();
                    }

                    return new ThumbnailImage(pixels, width, height);
                }
                finally
                {
                    if (bitmap != IntPtr.Zero)
                    {
                        NativeMethods.FPDFBitmap_Destroy(bitmap);
                    }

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
        }

        private static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            // Explorer's thumbnail process doesn't search our folder for DLLs, so load pdfium.dll from beside this
            // DLL first; later lookups by name then find the module already loaded.
            var folder = ModuleLocator.ModuleFolder();
            if (folder is not null && File.Exists(Path.Combine(folder, "pdfium.dll")))
            {
                NativeMethods.LoadLibraryEx(Path.Combine(folder, "pdfium.dll"), IntPtr.Zero, NativeMethods.LoadWithAlteredSearchPath);
            }

            NativeMethods.FPDF_InitLibrary();
            _initialized = true;
        }
    }
}
