namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One operator from a page's content stream, with its numeric operands and its name operand (such as the XObject
    /// name of <c>Do</c>). Only what is needed to follow where images are drawn.
    /// </summary>
    public sealed record ContentOperator(string Name, IReadOnlyList<double> Numbers, string? Operand = null);
}
