using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// What an XObject name refers to: an image, or a form with its own content, matrix and resources.
    /// </summary>
    /// <param name="Id">Identifies the object across pages (its object number).</param>
    /// <param name="IsForm">True for a form XObject, false for an image.</param>
    /// <param name="Content">A form's operators; empty for an image.</param>
    /// <param name="Matrix">A form's /Matrix.</param>
    /// <param name="Resources">The names a form's content can use; null for an image.</param>
    public sealed record XObjectInfo(int Id, bool IsForm, IReadOnlyList<ContentOperator> Content, AffineMatrix Matrix, IXObjectResolver? Resources);
}
