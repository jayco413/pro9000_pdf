namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The CRC-32 that PNG chunks end with (ISO 3309, the same one zip uses). Start with <see cref="Initial"/>, feed
    /// bytes with <see cref="Update"/>, then call <see cref="Finish"/>.
    /// </summary>
    public static class PngCrc
    {
        /// <summary>The running value before any bytes.</summary>
        public const uint Initial = 0xFFFFFFFF;

        private static readonly uint[] Table = BuildTable();

        /// <summary>Adds <paramref name="bytes"/> to a running value.</summary>
        public static uint Update(uint crc, ReadOnlySpan<byte> bytes)
        {
            foreach (var value in bytes)
            {
                crc = Table[(crc ^ value) & 0xFF] ^ (crc >> 8);
            }

            return crc;
        }

        /// <summary>The CRC of everything added so far.</summary>
        public static uint Finish(uint crc) => crc ^ 0xFFFFFFFF;

        private static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                }

                table[n] = c;
            }

            return table;
        }
    }
}
