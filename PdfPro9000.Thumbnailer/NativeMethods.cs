using System.Runtime.InteropServices;

namespace PdfPro9000.Thumbnailer
{
    /// <summary>
    /// The few PDFium functions the thumbnailer needs. libpdfium.so is installed beside the program.
    /// </summary>
    internal static partial class NativeMethods
    {
        public const int BitmapBgrx = 3;
        public const int RenderAnnotations = 0x01;

        private const string Pdfium = "pdfium";

        [LibraryImport(Pdfium)]
        public static partial void FPDF_InitLibrary();

        [LibraryImport(Pdfium)]
        public static partial IntPtr FPDF_LoadMemDocument64(IntPtr data, nuint size, IntPtr password);

        [LibraryImport(Pdfium)]
        public static partial void FPDF_CloseDocument(IntPtr document);

        [LibraryImport(Pdfium)]
        public static partial int FPDF_GetPageCount(IntPtr document);

        [LibraryImport(Pdfium)]
        public static partial IntPtr FPDF_LoadPage(IntPtr document, int index);

        [LibraryImport(Pdfium)]
        public static partial void FPDF_ClosePage(IntPtr page);

        [LibraryImport(Pdfium)]
        public static partial float FPDF_GetPageWidthF(IntPtr page);

        [LibraryImport(Pdfium)]
        public static partial float FPDF_GetPageHeightF(IntPtr page);

        [LibraryImport(Pdfium)]
        public static partial IntPtr FPDFBitmap_CreateEx(int width, int height, int format, IntPtr buffer, int stride);

        [LibraryImport(Pdfium)]
        public static partial int FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

        [LibraryImport(Pdfium)]
        public static partial void FPDFBitmap_Destroy(IntPtr bitmap);

        [LibraryImport(Pdfium)]
        public static partial void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);
    }
}
