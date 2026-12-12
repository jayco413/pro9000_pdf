using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// PDFium's FPDF_LIBRARY_CONFIG, version 2: no extra font paths, and PDFium creates its own V8 isolate for form
    /// JavaScript.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct LibraryConfig
    {
        public int Version;
        public IntPtr UserFontPaths;
        public IntPtr Isolate;
        public uint V8EmbedderSlot;
    }
}
