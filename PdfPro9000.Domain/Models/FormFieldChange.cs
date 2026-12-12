namespace PdfPro9000.Domain.Models
{
    /// <summary>New properties for an existing field (for a radio button, its whole group).</summary>
    /// <param name="NewName">The field's new name: the last part only, without dots. Unchanged when equal to the current one.</param>
    /// <param name="Tooltip">Help text a viewer shows when pointing at the field; empty for none.</param>
    /// <param name="Required">True when the field must be filled before the form is submitted.</param>
    /// <param name="ReadOnly">True when the person filling the form can't change the field.</param>
    /// <param name="Options">The choices, for a dropdown or list box; ignored for other kinds.</param>
    public sealed record FormFieldChange(string NewName, string Tooltip, bool Required, bool ReadOnly, IReadOnlyList<string> Options);
}
