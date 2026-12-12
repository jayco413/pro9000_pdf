namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// What "Remove hidden information" takes out of a document.
    /// </summary>
    /// <param name="Metadata">Document properties (title, author, dates, producer) and XMP metadata.</param>
    /// <param name="Scripts">JavaScript and actions that run on their own (on open, on page or field events).</param>
    /// <param name="Attachments">Attached files.</param>
    /// <param name="Comments">Comments and markup (form fields and links stay).</param>
    /// <param name="PrivateData">Data other programs keep for themselves inside the file.</param>
    public sealed record SanitizeOptions(bool Metadata = true, bool Scripts = true, bool Attachments = true, bool Comments = false, bool PrivateData = true);
}
