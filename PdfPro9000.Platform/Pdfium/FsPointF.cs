using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>PDFium's FS_POINTF.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FsPointF
    {
        public float X;
        public float Y;
    }
}
