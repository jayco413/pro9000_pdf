using System.Buffers.Binary;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Ocr
{
    /// <summary>
    /// Encodes a rendered page as an uncompressed 24-bit BMP, the simplest image format Tesseract's image library reads
    /// from memory. The pixels are premultiplied, so transparent areas are composited onto white rather than reading as black.
    /// </summary>
    internal static class BmpEncoder
    {
        private const int FileHeaderSize = 14;
        private const int InfoHeaderSize = 40;

        public static byte[] Encode(RenderedPage page)
        {
            var rowSize = ((page.Width * 3) + 3) & ~3;
            var imageSize = rowSize * page.Height;
            var bytes = new byte[FileHeaderSize + InfoHeaderSize + imageSize];
            var span = bytes.AsSpan();

            span[0] = (byte)'B';
            span[1] = (byte)'M';
            BinaryPrimitives.WriteInt32LittleEndian(span[2..], bytes.Length);
            BinaryPrimitives.WriteInt32LittleEndian(span[10..], FileHeaderSize + InfoHeaderSize);

            var info = span[FileHeaderSize..];
            BinaryPrimitives.WriteInt32LittleEndian(info, InfoHeaderSize);
            BinaryPrimitives.WriteInt32LittleEndian(info[4..], page.Width);
            BinaryPrimitives.WriteInt32LittleEndian(info[8..], page.Height); // positive: rows stored bottom-up
            BinaryPrimitives.WriteInt16LittleEndian(info[12..], 1);
            BinaryPrimitives.WriteInt16LittleEndian(info[14..], 24);
            BinaryPrimitives.WriteInt32LittleEndian(info[20..], imageSize);

            var pixels = page.Pixels;
            var data = span[(FileHeaderSize + InfoHeaderSize)..];
            for (var y = 0; y < page.Height; y++)
            {
                var source = y * page.Stride;
                var target = data.Slice((page.Height - 1 - y) * rowSize, rowSize);
                for (var x = 0; x < page.Width; x++)
                {
                    var p = source + (x * 4);
                    // Premultiplied color over white: color + (1 - alpha) * white.
                    var white = 255 - pixels[p + 3];
                    target[x * 3] = (byte)Math.Min(255, pixels[p] + white);
                    target[(x * 3) + 1] = (byte)Math.Min(255, pixels[p + 1] + white);
                    target[(x * 3) + 2] = (byte)Math.Min(255, pixels[p + 2] + white);
                }
            }

            return bytes;
        }
    }
}
