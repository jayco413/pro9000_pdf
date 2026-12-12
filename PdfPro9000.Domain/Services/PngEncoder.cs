using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Writes a PNG file from rendered pixels: 8-bit RGB, no interlacing, no row filters. Enough for page thumbnails,
    /// with no image library needed.
    /// </summary>
    public static class PngEncoder
    {
        private static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

        /// <summary>
        /// Encodes top-down BGRX pixels (4 bytes a pixel, blue first, no row padding; the fourth byte is ignored).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The width or height is less than 1.</exception>
        /// <exception cref="ArgumentException">There are fewer than width × height × 4 bytes.</exception>
        public static byte[] EncodeBgrx(ReadOnlySpan<byte> pixels, int width, int height)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
            if (pixels.Length < (long)width * height * 4)
            {
                throw new ArgumentException("There are fewer pixels than the width and height need.", nameof(pixels));
            }

            using var png = new MemoryStream();
            png.Write(Signature);
            WriteChunk(png, "IHDR", Header(width, height));
            WriteChunk(png, "IDAT", CompressRows(pixels, width, height));
            WriteChunk(png, "IEND", []);
            return png.ToArray();
        }

        private static byte[] Header(int width, int height)
        {
            var header = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
            header[8] = 8; // bits per sample
            header[9] = 2; // color type: RGB
            return header; // compression, filter and interlace methods stay 0
        }

        private static byte[] CompressRows(ReadOnlySpan<byte> pixels, int width, int height)
        {
            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                var row = new byte[1 + (width * 3)];
                for (var y = 0; y < height; y++)
                {
                    var source = pixels.Slice(y * width * 4, width * 4);
                    row[0] = 0; // filter type: none
                    for (var x = 0; x < width; x++)
                    {
                        row[1 + (x * 3)] = source[(x * 4) + 2];
                        row[2 + (x * 3)] = source[(x * 4) + 1];
                        row[3 + (x * 3)] = source[x * 4];
                    }

                    zlib.Write(row);
                }
            }

            return compressed.ToArray();
        }

        private static void WriteChunk(Stream png, string type, byte[] data)
        {
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);

            var typeBytes = Encoding.ASCII.GetBytes(type);
            png.Write(typeBytes);
            png.Write(data);

            var crc = PngCrc.Update(PngCrc.Initial, typeBytes);
            crc = PngCrc.Update(crc, data);
            BinaryPrimitives.WriteUInt32BigEndian(number, PngCrc.Finish(crc));
            png.Write(number);
        }
    }
}
