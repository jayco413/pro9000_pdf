namespace PdfPro9000.Domain.Models
{
    /// <summary>A form field to add: what kind it is, its name and where its box goes on the page.</summary>
    /// <param name="Kind">The kind of field.</param>
    /// <param name="Name">The field's name; for a radio button, the name of its group.</param>
    /// <param name="PageIndex">The page the field goes on.</param>
    /// <param name="Rect">The field's box in page space.</param>
    public sealed record FormFieldSpec(FormFieldKind Kind, string Name, int PageIndex, PdfRect Rect)
    {
        /// <summary>The choices of a dropdown or list box.</summary>
        public IReadOnlyList<string> Options { get; init; } = Array.Empty<string>();

        /// <summary>For a radio button: the value the group takes when this button is chosen.</summary>
        public string RadioValue { get; init; } = string.Empty;

        /// <summary>Help text a viewer shows when pointing at the field.</summary>
        public string Tooltip { get; init; } = string.Empty;

        /// <summary>True when the field must be filled before the form is submitted.</summary>
        public bool Required { get; init; }

        /// <summary>Draw a border around the field. Fields found on a drawn line or box don't need one.</summary>
        public bool Border { get; init; } = true;
    }
}
