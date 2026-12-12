using System.Buffers.Binary;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Reads the resolution stored in a PNG (pHYs chunk) or JPEG (JFIF header), so images become pages of the size
    /// they were scanned at. Returns 0 when the file doesn't say.
    /// </summary>
    public static class ImageDpiReader
    {
        private const double InchesPerMeter = 0.0254;
        private const double CentimetersPerInch = 2.54;

        /// <summary>Reads the horizontal and vertical resolution from the file's header.</summary>
        /// <param name="file">The whole image file.</param>
        /// <returns>Dots per inch on each axis, or zeros when the file isn't a PNG or JPEG or doesn't record it.</returns>
        public static (double DpiX, double DpiY) Read(ReadOnlySpan<byte> file)
        {
            if (file.Length > 8 && file[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            {
                return ReadPng(file);
            }

            if (file.Length > 4 && file[0] == 0xFF && file[1] == 0xD8)
            {
                return ReadJfif(file);
            }

            return (0, 0);
        }

        private static (double, double) ReadPng(ReadOnlySpan<byte> file)
        {
            var offset = 8;
            while (offset + 12 <= file.Length)
            {
                var length = (int)BinaryPrimitives.ReadUInt32BigEndian(file[offset..]);
                var type = file.Slice(offset + 4, 4);
                if (length < 0 || offset + 12 + length > file.Length || type.SequenceEqual("IDAT"u8))
                {
                    break;
                }

                // pHYs: pixels per unit X and Y, then the unit (1 = meter).
                if (type.SequenceEqual("pHYs"u8) && length >= 9 && file[offset + 16] == 1)
                {
                    var x = BinaryPrimitives.ReadUInt32BigEndian(file[(offset + 8)..]);
                    var y = BinaryPrimitives.ReadUInt32BigEndian(file[(offset + 12)..]);
                    return (x * InchesPerMeter, y * InchesPerMeter);
                }

                offset += 12 + length;
            }

            return (0, 0);
        }

        private static (double, double) ReadJfif(ReadOnlySpan<byte> file)
        {
            // APP0 "JFIF\0", version (2 bytes), units (1 = dots per inch, 2 = per centimeter), X and Y density.
            const int App0 = 2;
            if (file.Length < App0 + 16 || file[App0] != 0xFF || file[App0 + 1] != 0xE0 || !file.Slice(App0 + 4, 5).SequenceEqual("JFIF\0"u8))
            {
                return (0, 0);
            }

            var units = file[App0 + 11];
            double x = BinaryPrimitives.ReadUInt16BigEndian(file[(App0 + 12)..]);
            double y = BinaryPrimitives.ReadUInt16BigEndian(file[(App0 + 14)..]);
            return units switch
            {
                1 => (x, y),
                2 => (x * CentimetersPerInch, y * CentimetersPerInch),
                _ => (0, 0),
            };
        }
    }
}
