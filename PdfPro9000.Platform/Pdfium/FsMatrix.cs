using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>PDFium's FS_MATRIX: [a b c d e f].</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FsMatrix
    {
        public float A;
        public float B;
        public float C;
        public float D;
        public float E;
        public float F;

        public static FsMatrix Rotation(double degrees, double x, double y, double scaleX = 1, double scaleY = 1)
        {
            var radians = degrees * Math.PI / 180;
            var cos = Math.Cos(radians);
            var sin = Math.Sin(radians);
            return new FsMatrix
            {
                A = (float)(cos * scaleX),
                B = (float)(sin * scaleX),
                C = (float)(-sin * scaleY),
                D = (float)(cos * scaleY),
                E = (float)x,
                F = (float)y,
            };
        }
    }
}
