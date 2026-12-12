using System.Globalization;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Formats byte counts for the Document Properties window ("1.4 MB (1,468,006 bytes)").
    /// </summary>
    public static class FileSizeFormatter
    {
        /// <summary>Formats <paramref name="bytes"/> as the rounded size in the largest fitting unit plus the exact count, or just the count under 1 KB.</summary>
        public static string Format(long bytes)
        {
            string[] units = { "bytes", "KB", "MB", "GB", "TB" };
            double size = bytes;
            var unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }

            var exact = bytes.ToString("N0", CultureInfo.CurrentCulture);
            return unit == 0 ? $"{exact} bytes" : string.Format(CultureInfo.CurrentCulture, "{0:0.#} {1} ({2} bytes)", size, units[unit], exact);
        }
    }
}
