using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// A white box to sign in with a mouse, pen or finger. Keeps the strokes as points so the signature can be drawn
    /// again at any size.
    /// </summary>
    public sealed class SignaturePad : Control
    {
        /// <summary>The ink color used on screen and in the saved image.</summary>
        public static readonly Color InkColor = Color.FromRgb(0x10, 0x20, 0x60);

        /// <summary>The stroke width in device-independent units.</summary>
        public const double InkWidth = 3;

        private static readonly IPen InkPen = new ImmutablePen(new ImmutableSolidColorBrush(InkColor), InkWidth, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        private readonly List<List<Point>> _strokes = new();
        private List<Point>? _current;

        /// <summary>Creates an empty pad with a crosshair cursor.</summary>
        public SignaturePad()
        {
            Cursor = new Cursor(StandardCursorType.Cross);
            ClipToBounds = true;
        }

        /// <summary>The strokes drawn so far, in the pad's device-independent units; each stroke is the points of one press-drag-release.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Strokes => _strokes;

        /// <summary>True when nothing has been drawn.</summary>
        public bool IsEmpty => _strokes.Count == 0;

        /// <summary>Erases the signature so the person can start again.</summary>
        public void Clear()
        {
            _strokes.Clear();
            _current = null;
            InvalidateVisual();
        }

        /// <summary>Draws strokes as smooth lines; used both on screen and for the saved image.</summary>
        public static void DrawStrokes(DrawingContext context, IEnumerable<IReadOnlyList<Point>> strokes)
        {
            foreach (var stroke in strokes)
            {
                if (stroke.Count == 1)
                {
                    context.DrawEllipse(InkPen.Brush, null, stroke[0], InkWidth / 2, InkWidth / 2);
                    continue;
                }

                var geometry = new StreamGeometry();
                using (var figure = geometry.Open())
                {
                    figure.BeginFigure(stroke[0], false);
                    for (var i = 1; i < stroke.Count; i++)
                    {
                        figure.LineTo(stroke[i]);
                    }

                    figure.EndFigure(false);
                }

                context.DrawGeometry(null, InkPen, geometry);
            }
        }

        /// <summary>Draws the white background and the strokes.</summary>
        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(Brushes.White, null, new Rect(Bounds.Size));
            DrawStrokes(context, _strokes);
        }

        /// <summary>Starts a new stroke and captures the pointer so the stroke continues outside the pad.</summary>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            _current = new List<Point> { e.GetPosition(this) };
            _strokes.Add(_current);
            e.Pointer.Capture(this);
            e.Handled = true;
            InvalidateVisual();
        }

        /// <summary>Extends the current stroke with every point the pointer reported since the last move.</summary>
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (_current is null)
            {
                return;
            }

            // Pens and touch report points between frames; keep them all for a smooth line.
            foreach (var point in e.GetIntermediatePoints(this))
            {
                _current.Add(point.Position);
            }

            InvalidateVisual();
        }

        /// <summary>Ends the current stroke and releases the pointer.</summary>
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            _current = null;
            e.Pointer.Capture(null);
        }
    }
}
