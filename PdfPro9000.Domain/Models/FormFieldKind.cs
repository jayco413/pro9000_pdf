namespace PdfPro9000.Domain.Models
{
    /// <summary>The kinds of form field the editor can add and list.</summary>
    public enum FormFieldKind
    {
        /// <summary>A single-line text box.</summary>
        Text,
        /// <summary>A text box that takes several lines.</summary>
        MultilineText,
        /// <summary>A check box.</summary>
        CheckBox,
        /// <summary>One button of a radio group, where only one button can be chosen.</summary>
        RadioButton,
        /// <summary>A drop-down list of choices.</summary>
        Dropdown,
        /// <summary>A list of choices shown open.</summary>
        ListBox,
    }
}
