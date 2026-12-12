namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The editable document information fields.
    /// </summary>
    public sealed record MetadataUpdate(string Title, string Author, string Subject, string Keywords);
}
