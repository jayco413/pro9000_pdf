namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One character of a page's text layer, with its box in page space. Generated characters (line breaks PDFium
    /// adds between lines) have an empty box.
    /// </summary>
    public readonly record struct TextChar(char Value, PdfRect Box)
    {
        /// <summary>False for generated characters, such as the line breaks PDFium adds, which have no place on the page.</summary>
        public bool HasBox => !Box.IsEmpty;
    }
}
