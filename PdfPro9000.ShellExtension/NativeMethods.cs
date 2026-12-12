using System.Runtime.InteropServices;

namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// The few PDFium and Windows functions the thumbnail provider needs.
    /// </summary>
    internal static partial class NativeMethods
    {
        public const int BitmapBgrx = 3;
        public const int RenderAnnotations = 0x01;
        public const uint GetModuleFromAddress = 0x4;
        public const uint GetModuleUnchangedRefCount = 0x2;
        public const uint LoadWithAlteredSearchPath = 0x8;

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

        [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleExW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GetModuleHandleEx(uint flags, IntPtr address, out IntPtr module);

        [LibraryImport("kernel32.dll", EntryPoint = "GetModuleFileNameW", SetLastError = true)]
        public static unsafe partial uint GetModuleFileName(IntPtr module, char* fileName, uint size);

        [LibraryImport("kernel32.dll", EntryPoint = "LoadLibraryExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        public static partial IntPtr LoadLibraryEx(string fileName, IntPtr reserved, uint flags);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        public static unsafe partial IntPtr CreateDIBSection(IntPtr deviceContext, BitmapInfoHeader* info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    }
}
