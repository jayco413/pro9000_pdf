using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>PDFium's FPDF_IMAGEOBJ_METADATA.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ImageMetadata
    {
        public uint Width;
        public uint Height;
        public float HorizontalDpi;
        public float VerticalDpi;
        public uint BitsPerPixel;
        public int Colorspace;
        public int MarkedContentId;
    }
}
