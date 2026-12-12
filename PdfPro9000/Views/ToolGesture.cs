using PdfPro9000.Domain.Models;

namespace PdfPro9000.Views
{
    /// <summary>
    /// What a person did with an editing tool on a page, handed from the viewer to the document view to apply.
    /// </summary>
    public sealed record ToolGesture(EditorTool Tool, int PageIndex)
    {
        /// <summary>Where the gesture started, in PDF page space.</summary>
        public PdfPoint Start { get; init; }

        /// <summary>Where the gesture ended, in PDF page space.</summary>
        public PdfPoint End { get; init; }

        /// <summary>The dragged area in PDF page space.</summary>
        public PdfRect PdfRect { get; init; }

        /// <summary>
        /// The dragged area in points on the displayed (rotated) page, from its top-left corner. Zero-sized for a click.
        /// </summary>
        public ViewRect DisplayRect { get; init; }

        /// <summary>Freehand points in PDF page space.</summary>
        public IReadOnlyList<PdfPoint> Points { get; init; } = Array.Empty<PdfPoint>();

        /// <summary>Selected text as one rectangle per line, for highlight, underline and strikeout.</summary>
        public IReadOnlyList<PdfRect> LineRects { get; init; } = Array.Empty<PdfRect>();

        /// <summary>The selected text, used as the comment of a text markup.</summary>
        public string Text { get; init; } = string.Empty;
    }
}
