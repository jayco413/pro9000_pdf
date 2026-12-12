using System.Runtime.InteropServices;

namespace PdfPro9000.ShellExtension
{
    /// <summary>The Windows BITMAPINFOHEADER structure, for creating the thumbnail HBITMAP.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }
}
