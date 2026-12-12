using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>PDFium's FS_RECTF. Note the field order: left, top, right, bottom.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FsRectF
    {
        public float Left;
        public float Top;
        public float Right;
        public float Bottom;
    }
}
