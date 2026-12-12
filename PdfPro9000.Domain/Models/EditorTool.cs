namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The active tool in the document view.
    /// </summary>
    public enum EditorTool
    {
        /// <summary>Select text, annotations and content.</summary>
        Select,
        /// <summary>Drag to scroll the document.</summary>
        Hand,
        /// <summary>Highlight selected text.</summary>
        Highlight,
        /// <summary>Underline selected text.</summary>
        Underline,
        /// <summary>Strike out selected text.</summary>
        StrikeOut,
        /// <summary>Add a sticky note.</summary>
        Note,
        /// <summary>Draw freehand ink.</summary>
        Draw,
        /// <summary>Draw a rectangle.</summary>
        Rectangle,
        /// <summary>Draw an ellipse.</summary>
        Ellipse,
        /// <summary>Draw a straight line.</summary>
        Line,
        /// <summary>Draw a line with an arrowhead.</summary>
        Arrow,
        /// <summary>Add a text box comment.</summary>
        TextBox,
        /// <summary>Add a text box with a leader line pointing at something.</summary>
        Callout,
        /// <summary>Draw a cloud around what needs attention.</summary>
        Cloud,
        /// <summary>Place a rubber stamp.</summary>
        Stamp,
        /// <summary>Add text to the page itself.</summary>
        AddText,
        /// <summary>Place the saved signature.</summary>
        Signature,
        /// <summary>Place an image.</summary>
        Image,
        /// <summary>Mark areas to redact.</summary>
        Redact,
        /// <summary>Add a form field.</summary>
        FormField,
        /// <summary>Edit existing text and images in place.</summary>
        EditContent,
    }
}
