namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// User preferences, saved between sessions.
    /// </summary>
    public sealed class AppSettings
    {
        /// <summary>Light, dark, or following the operating system.</summary>
        public AppTheme Theme { get; set; } = AppTheme.System;

        /// <summary>How a newly opened document is zoomed.</summary>
        public ZoomMode DefaultZoomMode { get; set; } = ZoomMode.FitWidth;

        /// <summary>Whether pages show one or two to a row.</summary>
        public PageViewMode PageViewMode { get; set; } = PageViewMode.SingleContinuous;

        /// <summary>Show the navigation pane beside the document.</summary>
        public bool ShowNavigationPane { get; set; } = true;

        /// <summary>Name written as the author of comments and markup.</summary>
        public string AuthorName { get; set; } = Environment.UserName;

        /// <summary>Color of new highlights, as <c>#RRGGBB</c>.</summary>
        public string HighlightColor { get; set; } = "#FFEB3B";

        /// <summary>Color of new freehand ink, as <c>#RRGGBB</c>.</summary>
        public string InkColor { get; set; } = "#1E88E5";

        /// <summary>Stroke width of new freehand ink, in points (0.5 to 20).</summary>
        public double InkWidth { get; set; } = 2.0;

        /// <summary>Color of new shapes, as <c>#RRGGBB</c>.</summary>
        public string ShapeColor { get; set; } = "#E53935";

        /// <summary>Color of new added text, as <c>#RRGGBB</c>.</summary>
        public string TextColor { get; set; } = "#000000";

        /// <summary>Font size of new added text, in points (4 to 144).</summary>
        public double TextSize { get; set; } = 12.0;

        /// <summary>Reopen a document at the page it was last left on.</summary>
        public bool RestoreLastPage { get; set; } = true;

        /// <summary>Most recently opened files, newest first.</summary>
        public List<string> RecentFiles { get; set; } = new();

        /// <summary>Last page viewed per file path, used when <see cref="RestoreLastPage"/> is on.</summary>
        public Dictionary<string, int> LastPages { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>The saved signature as a PNG file path, or empty when none has been created.</summary>
        public string SignatureImagePath { get; set; } = string.Empty;

        /// <summary>True once the person has been offered to make PDF Pro 9000 the default PDF app, so it is offered once.</summary>
        public bool DefaultAppOffered { get; set; }

        /// <summary>A copy whose recent-files list and last-page map can be changed without touching this one.</summary>
        public AppSettings Clone()
        {
            var copy = (AppSettings)MemberwiseClone();
            copy.RecentFiles = new List<string>(RecentFiles);
            copy.LastPages = new Dictionary<string, int>(LastPages, StringComparer.OrdinalIgnoreCase);
            return copy;
        }
    }
}
