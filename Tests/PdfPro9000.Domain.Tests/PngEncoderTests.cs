using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class PngEncoderTests
    {
        [Fact]
        public void Crc_MatchesKnownValues()
        {
            // The standard CRC-32 check value, and the CRC every PNG's empty IEND chunk ends with.
            Assert.Equal(0xCBF43926u, PngCrc.Finish(PngCrc.Update(PngCrc.Initial, "123456789"u8)));
            Assert.Equal(0xAE426082u, PngCrc.Finish(PngCrc.Update(PngCrc.Initial, "IEND"u8)));
        }

        [Fact]
        public void EncodeBgrx_WritesAValidRgbPng()
        {
            // Two by two: red, green / blue, white, in BGRX order with junk in the unused fourth byte.
            byte[] pixels =
            [
                0, 0, 255, 9, 0, 255, 0, 9,
                255, 0, 0, 9, 255, 255, 255, 9,
            ];

            var png = PngEncoder.EncodeBgrx(pixels, 2, 2);

            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
            var chunks = ReadChunks(png);
            Assert.Equal(new[] { "IHDR", "IDAT", "IEND" }, chunks.Select(c => c.Type));

            var header = chunks[0].Data;
            Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(header));
            Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4)));
            Assert.Equal(new byte[] { 8, 2, 0, 0, 0 }, header[8..]);

            byte[] expectedRows =
            [
                0, 255, 0, 0, 0, 255, 0,
                0, 0, 0, 255, 255, 255, 255,
            ];
            Assert.Equal(expectedRows, Inflate(chunks[1].Data));
        }

        [Fact]
        public void EncodeBgrx_RejectsBadSizes()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PngEncoder.EncodeBgrx(new byte[4], 0, 1));
            Assert.Throws<ArgumentException>(() => PngEncoder.EncodeBgrx(new byte[4], 2, 1));
        }

        private static List<(string Type, byte[] Data)> ReadChunks(byte[] png)
        {
            var chunks = new List<(string Type, byte[] Data)>();
            var offset = 8;
            while (offset < png.Length)
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
                var typeAndData = png.AsSpan(offset + 4, 4 + length);
                var crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length));
                Assert.Equal(PngCrc.Finish(PngCrc.Update(PngCrc.Initial, typeAndData)), crc);
                chunks.Add((Encoding.ASCII.GetString(typeAndData[..4]), typeAndData[4..].ToArray()));
                offset += 12 + length;
            }

            return chunks;
        }

        private static byte[] Inflate(byte[] data)
        {
            using var zlib = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
            using var rows = new MemoryStream();
            zlib.CopyTo(rows);
            return rows.ToArray();
        }
    }
}
