namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How the zoom level follows the window size.
    /// </summary>
    public enum ZoomMode
    {
        /// <summary>A fixed percentage chosen by the user.</summary>
        Custom,

        /// <summary>The widest page fills the window width.</summary>
        FitWidth,

        /// <summary>A whole page fits in the window.</summary>
        FitPage,
    }
}
