namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// What a launch (or a second launch forwarded to the running app) asks for.
    /// </summary>
    /// <param name="Files">PDF or image files to open.</param>
    /// <param name="Page">One-based page to show in each file, if given (clamped to the file's last page).</param>
    /// <param name="Print">Open the print dialog for the files.</param>
    public sealed record StartupRequest(IReadOnlyList<string> Files, int? Page, bool Print);
}
