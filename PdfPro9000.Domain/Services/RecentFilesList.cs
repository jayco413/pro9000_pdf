namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Maintains the File &gt; Open Recent list: newest first, no duplicates (paths compare case-insensitively),
    /// limited length.
    /// </summary>
    public static class RecentFilesList
    {
        /// <summary>The list with <paramref name="path"/> moved or added to the front, cut to <paramref name="max"/> entries (at least one).</summary>
        public static List<string> Add(IEnumerable<string> current, string path, int max)
        {
            var list = current.Where(p => !p.Equals(path, StringComparison.OrdinalIgnoreCase)).ToList();
            list.Insert(0, path);
            return list.Take(Math.Max(1, max)).ToList();
        }

        /// <summary>The list without <paramref name="path"/>.</summary>
        public static List<string> Remove(IEnumerable<string> current, string path) =>
            current.Where(p => !p.Equals(path, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
