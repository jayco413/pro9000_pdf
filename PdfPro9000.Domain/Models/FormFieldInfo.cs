namespace PdfPro9000.Domain.Models
{
    /// <summary>A field already in the document, as listed for editing. A radio group lists once per button.</summary>
    /// <param name="Name">The field's full name (parent names joined with dots).</param>
    /// <param name="Kind">What sort of field it is.</param>
    /// <param name="PageIndex">The zero-based page this widget is on.</param>
    /// <param name="Rect">The widget's rectangle, in page points.</param>
    public sealed record FormFieldInfo(string Name, FormFieldKind Kind, int PageIndex, PdfRect Rect)
    {
        /// <summary>The choices of a dropdown or list box.</summary>
        public IReadOnlyList<string> Options { get; init; } = Array.Empty<string>();

        /// <summary>For a radio button: the value the group takes when this button is chosen.</summary>
        public string RadioValue { get; init; } = string.Empty;

        /// <summary>Help text a viewer shows when pointing at the field.</summary>
        public string Tooltip { get; init; } = string.Empty;

        /// <summary>True when the field must be filled before the form is submitted.</summary>
        public bool Required { get; init; }

        /// <summary>True when the field can't be changed by the person filling the form.</summary>
        public bool ReadOnly { get; init; }
    }
}
