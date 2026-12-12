namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Settings for Add Header &amp; Footer / page numbers.
    /// </summary>
    /// <param name="Template">Text with tokens: {page}, {total}, {date}, {file}.</param>
    /// <param name="Position">Corner or edge to place the text.</param>
    /// <param name="FontSize">Font size in points.</param>
    /// <param name="Margin">Distance from the page edges in points.</param>
    /// <param name="Color">Text color.</param>
    /// <param name="StartNumber">Number given to the first page in the range.</param>
    public sealed record HeaderFooterOptions(string Template, PagePosition Position, double FontSize, double Margin, MarkupColor Color, int StartNumber = 1);
}
