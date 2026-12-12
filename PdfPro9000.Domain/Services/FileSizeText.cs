using System.Globalization;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Writes byte counts for people: "820 KB", "3.4 MB".
    /// </summary>
    public static class FileSizeText
    {
        /// <summary>Formats <paramref name="bytes"/> in bytes under 1 KB, whole KB under 1 MB, and MB above (one decimal under 10 MB).</summary>
        public static string Format(long bytes)
        {
            if (bytes < 1024)
            {
                return string.Create(CultureInfo.CurrentCulture, $"{bytes} bytes");
            }

            if (bytes < 1024 * 1024)
            {
                return string.Create(CultureInfo.CurrentCulture, $"{Math.Max(1, Math.Round(bytes / 1024.0)):0} KB");
            }

            var megabytes = bytes / (1024.0 * 1024);
            return megabytes.ToString(megabytes < 10 ? "0.0" : "0", CultureInfo.CurrentCulture) + " MB";
        }

        /// <summary>How much smaller <paramref name="after"/> is than <paramref name="before"/>, as a whole percent.</summary>
        public static int PercentSaved(long before, long after) =>
            before <= 0 ? 0 : (int)Math.Round(100.0 * (before - after) / before);
    }
}
