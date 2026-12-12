namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Checks a signature's /ByteRange: two pieces of the file, before and after the signature's own hex string, that
    /// together must cover the file from its start, so nothing but the signature itself is left out.
    /// </summary>
    public static class SignatureByteRange
    {
        /// <param name="range">The four numbers: start and length of each piece.</param>
        /// <param name="fileLength">The file's length in bytes.</param>
        /// <param name="contentsLength">The signature's length in bytes (its hex string holds twice as many digits, plus angle brackets).</param>
        public static bool IsSound(IReadOnlyList<long> range, long fileLength, int contentsLength)
        {
            ArgumentNullException.ThrowIfNull(range);
            if (range.Count != 4 || range[0] != 0 || range[1] <= 0 || range[3] < 0 || range[2] <= range[1])
            {
                return false;
            }

            var gap = range[2] - range[1];
            return range[2] + range[3] <= fileLength && gap == (2L * contentsLength) + 2;
        }

        /// <summary>
        /// True when the gap between the signed ranges is exactly the signature's hex string: "&lt;", hex digits that decode
        /// to <paramref name="contents"/>, "&gt;". Otherwise the signed bytes could be wrapped around other content.
        /// </summary>
        public static bool GapHoldsContents(byte[] file, IReadOnlyList<long> range, byte[] contents)
        {
            ArgumentNullException.ThrowIfNull(file);
            ArgumentNullException.ThrowIfNull(range);
            ArgumentNullException.ThrowIfNull(contents);
            if (range.Count != 4)
            {
                return false;
            }

            var start = range[1];
            var end = range[2] - 1;
            if (start < 0 || end >= file.LongLength || end - start - 1 != 2L * contents.Length
                || file[start] != (byte)'<' || file[end] != (byte)'>')
            {
                return false;
            }

            for (var i = 0; i < contents.Length; i++)
            {
                var high = HexValue(file[start + 1 + (2 * i)]);
                var low = HexValue(file[start + 2 + (2 * i)]);
                if (high < 0 || low < 0 || ((high << 4) | low) != contents[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static int HexValue(byte b) => b switch
        {
            >= (byte)'0' and <= (byte)'9' => b - '0',
            >= (byte)'a' and <= (byte)'f' => b - 'a' + 10,
            >= (byte)'A' and <= (byte)'F' => b - 'A' + 10,
            _ => -1,
        };

        /// <summary>True when the second piece ends where the file does, so nothing was added after signing.</summary>
        public static bool CoversWholeFile(IReadOnlyList<long> range, long fileLength) =>
            range is { Count: 4 } && range[2] + range[3] == fileLength;
    }
}
