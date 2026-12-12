namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Names files created from a document: split parts, extracted pages and exported images.
    /// </summary>
    public static class OutputFileNamer
    {
        /// <summary>
        /// "Report (pages 1-3).pdf" for a group of pages, or "Report (page 4).pdf" for one page.
        /// </summary>
        public static string ForPages(string sourcePath, IReadOnlyList<int> pages, string extension = ".pdf")
        {
            var name = Path.GetFileNameWithoutExtension(sourcePath);
            var range = PageRangeParser.Format(pages);
            var label = pages.Count == 1 ? "page" : "pages";
            return $"{name} ({label} {range}){extension}";
        }

        /// <summary>
        /// "Report - Page 003.png", zero-padded so files sort in page order.
        /// </summary>
        public static string ForPageImage(string sourcePath, int pageIndex, int pageCount, string extension)
        {
            var name = Path.GetFileNameWithoutExtension(sourcePath);
            var digits = Math.Max(1, pageCount.ToString(System.Globalization.CultureInfo.InvariantCulture).Length);
            return $"{name} - Page {(pageIndex + 1).ToString(new string('0', digits), System.Globalization.CultureInfo.InvariantCulture)}{extension}";
        }

        /// <summary>
        /// Adds " (2)", " (3)" and so on until <paramref name="exists"/> says the name is free.
        /// </summary>
        public static string Unique(string path, Func<string, bool> exists)
        {
            if (!exists(path))
            {
                return path;
            }

            var directory = Path.GetDirectoryName(path) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(path);
            var extension = Path.GetExtension(path);
            for (var n = 2; ; n++)
            {
                var candidate = Path.Combine(directory, $"{name} ({n}){extension}");
                if (!exists(candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
