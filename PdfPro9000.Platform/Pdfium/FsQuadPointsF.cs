using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>PDFium's FS_QUADPOINTSF: four corners, written top-left, top-right, bottom-left, bottom-right as most PDF readers write them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FsQuadPointsF
    {
        public float X1;
        public float Y1;
        public float X2;
        public float Y2;
        public float X3;
        public float Y3;
        public float X4;
        public float Y4;
    }
}
