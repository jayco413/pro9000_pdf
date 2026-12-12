namespace PdfPro9000.Domain.Models
{
    /// <summary>How a page was redacted.</summary>
    public enum RedactionMethod
    {
        /// <summary>Only what was under the marks was removed; the rest of the page's text stays selectable.</summary>
        KeptText,

        /// <summary>The page was rebuilt as an image, because its content couldn't be edited safely.</summary>
        PageImage,
    }
}
