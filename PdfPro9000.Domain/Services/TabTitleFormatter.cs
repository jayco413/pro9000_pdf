namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Titles for document tabs and the window.
    /// </summary>
    public static class TabTitleFormatter
    {
        /// <summary>The file name, with an asterisk when there are unsaved changes.</summary>
        public static string Tab(string? path, bool isDirty, string untitled = "Untitled")
        {
            var name = string.IsNullOrEmpty(path) ? untitled : Path.GetFileName(path);
            return isDirty ? name + "*" : name;
        }

        /// <summary>The window title: the tab title then the app name, or just the app name when no document is open.</summary>
        public static string Window(string? tabTitle, string appName) =>
            string.IsNullOrEmpty(tabTitle) ? appName : $"{tabTitle} - {appName}";
    }
}
