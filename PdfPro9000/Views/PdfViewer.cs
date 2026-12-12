using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using PdfPro9000.Documents;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Services;
using PdfRenderOptions = PdfPro9000.Platform.Pdfium.RenderOptions;

namespace PdfPro9000.Views
{
    /// <summary>
    /// Continuous page view of one document. Draws only the pages in view: a quick whole-page preview, then a sharp
    /// render of the visible part at the current zoom and screen scale. Handles zoom, scrolling, text selection,
    /// links, form filling and the editing tools; tool results are raised as <see cref="Gesture"/> for the document
    /// view to apply. Keeps its own scroll position (raised through <see cref="ScrollChanged"/>) so the position
    /// stays small and exact at any document length.
    /// </summary>
    public sealed class PdfViewer : Control
    {
        private const double Gap = 12;
        private const double PreviewMaxPixels = 1200;
        private const long WholePageMaxPixels = 8_000_000;
        private const double DragThreshold = 3;
        private const double LineStep = 48;
        private const double WheelStep = 96;
        private const int KeepPreviewPages = 4;
        private const double HandleSize = 9;
        private const double MinStampSize = 8;
        private const int MoveHandle = 4;
        private const string StampSubtype = "Stamp";

        private static readonly IBrush ShadowBrush = new ImmutableSolidColorBrush(Color.FromArgb(0x38, 0, 0, 0));
        private static readonly IBrush SelectionBrush = new ImmutableSolidColorBrush(Color.FromArgb(0x60, 0x33, 0x99, 0xFF));
        private static readonly IBrush HitBrush = new ImmutableSolidColorBrush(Color.FromArgb(0x70, 0xFF, 0xD5, 0x00));
        private static readonly IBrush CurrentHitBrush = new ImmutableSolidColorBrush(Color.FromArgb(0x90, 0xFF, 0x8C, 0x00));
        private static readonly IBrush RedactionFill = new ImmutableSolidColorBrush(Color.FromArgb(0x50, 0xE5, 0x39, 0x35));
        private static readonly IPen RedactionPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35)), 1.5);
        private static readonly IPen AnnotationPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5)), 1.5, new ImmutableDashStyle(new double[] { 4, 2 }, 0));
        private static readonly IPen PageBorderPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)), 1);
        private static readonly Cursor ArrowCursor = new(StandardCursorType.Arrow);
        private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
        private static readonly Cursor IBeamCursor = new(StandardCursorType.Ibeam);
        private static readonly Cursor CrossCursor = new(StandardCursorType.Cross);
        private static readonly Cursor MoveCursor = new(StandardCursorType.SizeAll);
        private static readonly Cursor[] CornerCursors =
        {
            new(StandardCursorType.TopLeftCorner),
            new(StandardCursorType.TopRightCorner),
            new(StandardCursorType.BottomRightCorner),
            new(StandardCursorType.BottomLeftCorner),
        };
        private static readonly IBrush HandleFill = new ImmutableSolidColorBrush(Colors.White);
        private static readonly IPen ContentPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(0x90, 0x1E, 0x88, 0xE5)), 1, new ImmutableDashStyle(new double[] { 2, 2 }, 0));
        private static readonly IPen HandlePen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5)), 1.5);

        private readonly Dictionary<int, PageBitmaps> _bitmaps = new();
        private readonly Dictionary<int, IReadOnlyList<PageLink>> _links = new();
        private readonly HashSet<int> _linksRequested = new();
        private readonly List<PendingRedaction> _redactions = new();
        private PdfDocumentSession? _session;
        private PageLayout? _layout;
        private Vector _offset;
        private Size _viewport;
        private double _zoom = 1.0;
        private ZoomMode _zoomMode = ZoomMode.FitWidth;
        private PageViewMode _viewMode = PageViewMode.SingleContinuous;
        private EditorTool _tool = EditorTool.Select;
        private int _currentPage;
        private int _pinnedPage = -1;
        private bool _rendering;
        private bool _renderAgain;
        private double _scaling = 1;
        private TopLevel? _topLevel;
        private KeyModifiers _modifiers;
        private bool _spaceDown;

        private PagePress? _press;
        private Point _dragLocal;
        private bool _dragged;
        private List<PdfPoint>? _ink;
        private List<Point>? _inkLocal;
        private PageLink? _pressLink;
        private bool _panning;
        private Point _panStart;
        private Vector _panStartOffset;
        private bool _resolvingPress;
        private Point? _pendingRelease;
        private int _pressSerial;

        private bool _formFocused;
        private bool _formPressed;
        private int _formPage = -1;
        private int _formOpsPending;
        private Task _formChain = Task.CompletedTask;

        private TextRange? _selection;
        private IReadOnlyList<SearchHit> _hits = Array.Empty<SearchHit>();
        private int _currentHit = -1;
        private IReadOnlyList<AnnotationInfo> _annotations = Array.Empty<AnnotationInfo>();
        private AnnotationInfo? _selectedAnnotation;
        private IReadOnlyList<ContentItem> _contentItems = Array.Empty<ContentItem>();
        private ContentItem? _selectedContent;
        private int _reshapeHandle = -1;
        private Rect _reshapeStart;
        private Rect _reshapeRect;

        /// <summary>Creates an empty viewer; call <see cref="Attach"/> to show a document.</summary>
        public PdfViewer()
        {
            Focusable = true;
            ClipToBounds = true;
            Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
        }

        /// <summary>A tool was used on a page; the document view applies it.</summary>
        public event EventHandler<ToolGesture>? Gesture;

        /// <summary>A link was clicked.</summary>
        public event EventHandler<PageLink>? LinkActivated;

        /// <summary>A different page became the current page.</summary>
        public event EventHandler? CurrentPageChanged;

        /// <summary>The zoom factor or zoom mode was set.</summary>
        public event EventHandler? ZoomChanged;

        /// <summary>The scroll position, the scrollable size or the viewport changed.</summary>
        public event EventHandler? ScrollChanged;

        /// <summary>The text selection changed or was cleared.</summary>
        public event EventHandler? SelectionChanged;

        /// <summary>A different comment was selected, or the selection was cleared.</summary>
        public event EventHandler? AnnotationSelected;

        /// <summary>A comment was double-clicked.</summary>
        public event EventHandler<AnnotationInfo>? AnnotationActivated;

        /// <summary>A placed signature or image was moved or resized; carries its new rectangle in page space.</summary>
        public event EventHandler<StampReshape>? StampReshaped;

        /// <summary>A different tool was chosen.</summary>
        public event EventHandler? ToolChanged;

        /// <summary>A line of text or an image was double-clicked with the edit content tool.</summary>
        public event EventHandler<ContentItem>? ContentActivated;

        /// <summary>A line of text or an image was dragged or resized; the rectangle is its new box in page space.</summary>
        public event EventHandler<(ContentItem Item, PdfRect Rect)>? ContentReshaped;

        /// <summary>Delete was pressed with a line of text or an image selected.</summary>
        public event EventHandler<ContentItem>? ContentDeleteRequested;

        /// <summary>Delete was pressed with a comment selected.</summary>
        public event EventHandler? DeleteRequested;

        /// <summary>Redaction marks were added or cleared.</summary>
        public event EventHandler? RedactionsChanged;

        /// <summary>A form event failed in PDFium.</summary>
        public event EventHandler<Exception>? OperationFailed;

        /// <summary>
        /// The tool the pointer uses. Changing it cancels any gesture in progress, and leaving the edit content tool
        /// clears its items and selection.
        /// </summary>
        public EditorTool Tool
        {
            get => _tool;
            set
            {
                var changed = _tool != value;
                _tool = value;
                CancelGesture();
                if (value != EditorTool.EditContent)
                {
                    _selectedContent = null;
                    SetContentItems(Array.Empty<ContentItem>());
                }

                UpdateCursor(null);
                if (changed)
                {
                    ToolChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>The editable text lines and images to outline and pick with the edit content tool.</summary>
        public void SetContentItems(IReadOnlyList<ContentItem> items)
        {
            _contentItems = items ?? Array.Empty<ContentItem>();
            if (_selectedContent is { } selected)
            {
                // Keep the selection on the same thing after the page is read again.
                _selectedContent = _contentItems.FirstOrDefault(i => i.PageIndex == selected.PageIndex && i.Kind == selected.Kind
                    && Math.Abs(i.Bounds.Left - selected.Bounds.Left) < 1 && Math.Abs(i.Bounds.Top - selected.Bounds.Top) < 1);
            }

            InvalidateVisual();
        }

        /// <summary>The text line or image selected with the edit content tool, or null.</summary>
        public ContentItem? SelectedContent => _selectedContent;

        /// <summary>The smallest editable item under a point, so text on top of a picture is picked before it.</summary>
        private ContentItem? ContentAt(int pageIndex, PdfPoint point) => _contentItems
            .Where(i => i.PageIndex == pageIndex && i.Bounds.Inflate(2).Contains(point))
            .OrderBy(i => i.Bounds.Width * i.Bounds.Height)
            .FirstOrDefault();

        /// <summary>The zoom factor in use, where 1.0 is actual size; a fit mode works this out from the viewport.</summary>
        public double Zoom => _zoom;

        /// <summary>Whether the zoom fits the width, fits the page, or is a custom factor.</summary>
        public ZoomMode ZoomMode => _zoomMode;

        /// <summary>How pages are arranged, such as one continuous column; changing it lays the pages out again.</summary>
        public PageViewMode ViewMode
        {
            get => _viewMode;
            set
            {
                if (_viewMode != value)
                {
                    _viewMode = value;
                    RebuildLayout(new Point(0, 0));
                }
            }
        }

        /// <summary>Zero-based index of the page shown as current: the one most in view, or the last one gone to.</summary>
        public int CurrentPage => _currentPage;

        /// <summary>True while a form field on the page has keyboard focus, so keys go to the field.</summary>
        public bool IsFormFieldFocused => _formFocused;

        /// <summary>The selected text, which is always on one page, or null when nothing is selected.</summary>
        public TextRange? Selection => _selection;

        /// <summary>The selected comment, or null.</summary>
        public AnnotationInfo? SelectedAnnotation => _selectedAnnotation;

        /// <summary>Areas marked for redaction that haven't been applied yet. They exist only in the view, not the file.</summary>
        public IReadOnlyList<PendingRedaction> PendingRedactions => _redactions;

        /// <summary>Largest render in pixels along either side; larger views are rendered in parts.</summary>
        public int MaxRenderPixels { get; set; } = 4096;

        /// <summary>Color of the stroke previewed while drawing with the draw tool.</summary>
        public MarkupColor InkColor { get; set; } = MarkupColor.Blue;

        /// <summary>Width in points of the stroke previewed while drawing; it scales with the zoom.</summary>
        public double InkWidth { get; set; } = 2;

        /// <summary>Color of the outline previewed while dragging out a shape, box or line.</summary>
        public MarkupColor ShapeColor { get; set; } = MarkupColor.Red;

        /// <summary>Width of all the laid-out pages at the current zoom, in view units; the scrollable width.</summary>
        public double ExtentWidth => _layout?.Width ?? 0;

        /// <summary>Height of all the laid-out pages at the current zoom, in view units; the scrollable height.</summary>
        public double ExtentHeight => _layout?.Height ?? 0;

        /// <summary>Width of the visible area.</summary>
        public double ViewportWidth => _viewport.Width;

        /// <summary>Height of the visible area.</summary>
        public double ViewportHeight => _viewport.Height;

        /// <summary>How far the view is scrolled sideways, in view units.</summary>
        public double HorizontalOffset => _offset.X;

        /// <summary>How far the view is scrolled down, in view units.</summary>
        public double VerticalOffset => _offset.Y;

        /// <summary>Shows a document from its first page, replacing any shown before, and follows its changes.</summary>
        public void Attach(PdfDocumentSession session)
        {
            Detach();
            _session = session;
            session.Changed += OnDocumentChanged;
            _currentPage = 0;
            RebuildLayout(new Point(0, 0));
        }

        /// <summary>Stops showing the document and drops its cached renders, links and redaction marks.</summary>
        public void Detach()
        {
            if (_session is not null)
            {
                _session.Changed -= OnDocumentChanged;
            }

            _session = null;
            _layout = null;
            ClearBitmaps();
            _links.Clear();
            _linksRequested.Clear();
            _redactions.Clear();
            InvalidateVisual();
        }

        /// <summary>Sets a custom zoom, keeping the point under <paramref name="anchor"/> (default: the center) in place.</summary>
        public void SetZoom(double zoom, Point? anchor = null)
        {
            _zoomMode = ZoomMode.Custom;
            _zoom = ZoomCalculator.Clamp(zoom);
            RebuildLayout(anchor ?? new Point(_viewport.Width / 2, _viewport.Height / 2));
            ZoomChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Uses a zoom mode, such as fit width or fit page; fit page also scrolls to the top of the current page.</summary>
        public void SetZoomMode(ZoomMode mode)
        {
            _zoomMode = mode;
            var page = _currentPage;
            RebuildLayout(new Point(0, 0));
            if (mode == ZoomMode.FitPage)
            {
                GoToPage(page);
            }

            ZoomChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Scrolls to the top of a page (clamped to the document) and makes it the current page, even if a page
        /// below it fills more of the view.
        /// </summary>
        public void GoToPage(int index)
        {
            if (_layout is null || _layout.PageCount == 0)
            {
                return;
            }

            index = Math.Clamp(index, 0, _layout.PageCount - 1);
            var rect = _layout.PageRect(index);
            ScrollTo(_offset.X, rect.Y - Gap);
            _pinnedPage = index;
            SetCurrentPage(index);
        }

        /// <summary>Scrolls so an area of a page is in view, if it isn't already.</summary>
        public void ScrollIntoView(int pageIndex, PdfRect area)
        {
            if (_session is null || _layout is null || pageIndex >= _layout.PageCount)
            {
                return;
            }

            var page = _layout.PageRect(pageIndex);
            var view = PageTransform.ToView(_session.Pages[pageIndex], area, _layout.Scale);
            var left = page.X + view.X;
            var top = page.Y + view.Y;
            var x = left < _offset.X || left + view.Width > _offset.X + _viewport.Width ? left - (_viewport.Width / 3) : _offset.X;
            var y = top < _offset.Y || top + view.Height > _offset.Y + _viewport.Height ? top - (_viewport.Height / 3) : _offset.Y;
            ScrollTo(x, y);
        }

        /// <summary>Highlights search results; the current one is drawn in a stronger color.</summary>
        /// <param name="hits">Every result in the document.</param>
        /// <param name="current">Index of the current result in <paramref name="hits"/>, or -1 for none.</param>
        public void ShowSearchHits(IReadOnlyList<SearchHit> hits, int current)
        {
            _hits = hits;
            _currentHit = current;
            InvalidateVisual();
        }

        /// <summary>
        /// Sets the comments to outline and pick on the pages. The selected comment stays selected when it is still
        /// there after the comments are read again.
        /// </summary>
        public void SetAnnotations(IReadOnlyList<AnnotationInfo> annotations)
        {
            _annotations = annotations;
            if (_selectedAnnotation is { } selected && !annotations.Contains(selected))
            {
                // An edit (such as a resize) re-reads the annotations; keep the same one selected.
                SelectAnnotation(annotations.FirstOrDefault(a => a.PageIndex == selected.PageIndex && a.AnnotationIndex == selected.AnnotationIndex && a.Subtype == selected.Subtype));
            }

            InvalidateVisual();
        }

        /// <summary>Selects a comment on the page, or none with null, and raises <see cref="AnnotationSelected"/> if it changed.</summary>
        public void SelectAnnotation(AnnotationInfo? annotation)
        {
            if (_selectedAnnotation == annotation)
            {
                return;
            }

            _selectedAnnotation = annotation;
            AnnotationSelected?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }

        /// <summary>Adds redaction marks found by search, skipping any already marked.</summary>
        public void AddRedactions(IEnumerable<PendingRedaction> marks)
        {
            foreach (var mark in marks)
            {
                if (!_redactions.Contains(mark))
                {
                    _redactions.Add(mark);
                }
            }

            RedactionsChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }

        /// <summary>Removes every redaction mark, such as after they have been applied.</summary>
        public void ClearRedactions()
        {
            _redactions.Clear();
            RedactionsChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }

        /// <summary>Clears the text selection, if there is one.</summary>
        public void ClearSelection()
        {
            if (_selection is null)
            {
                return;
            }

            _selection = null;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }

        /// <summary>Selects all the text on the current page.</summary>
        public async Task SelectAllAsync()
        {
            if (_session is null || _session.Pages.Count == 0)
            {
                return;
            }

            var page = _currentPage;
            var text = await _session.GetTextAsync(page);
            _selection = new TextRange(page, 0, text.Chars.Count);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }

        /// <summary>Reads the selected text, for copying.</summary>
        /// <returns>The selected text, or an empty string when nothing is selected.</returns>
        public async Task<string> GetSelectedTextAsync()
        {
            if (_session is null || _selection is not { IsEmpty: false } selection)
            {
                return string.Empty;
            }

            var text = await _session.GetTextAsync(selection.PageIndex);
            return TextGeometry.Extract(text, selection);
        }

        /// <summary>Re-renders one page, such as after typing into a form field on it.</summary>
        public void InvalidatePage(int pageIndex)
        {
            if (_bitmaps.TryGetValue(pageIndex, out var entry))
            {
                entry.PreviewVersion = -1;
                entry.DetailVersion = -1;
            }

            ScheduleRender();
        }

        /// <summary>Commits and leaves any focused form field.</summary>
        public void KillFormFocus()
        {
            if (!_formFocused || _session is null)
            {
                return;
            }

            _formFocused = false;
            var session = _session;
            RunForm(() => session.Document.FormKillFocusAsync(), _formPage);
        }

        /// <summary>Waits for queued form events to reach PDFium, so a save sees everything typed.</summary>
        public Task FlushFormAsync() => _formChain;

        /// <summary>Scrolls up by one line step.</summary>
        public void LineUp() => ScrollTo(_offset.X, _offset.Y - LineStep);

        /// <summary>Scrolls down by one line step.</summary>
        public void LineDown() => ScrollTo(_offset.X, _offset.Y + LineStep);

        /// <summary>Scrolls left by one line step.</summary>
        public void LineLeft() => ScrollTo(_offset.X - LineStep, _offset.Y);

        /// <summary>Scrolls right by one line step.</summary>
        public void LineRight() => ScrollTo(_offset.X + LineStep, _offset.Y);

        /// <summary>Scrolls up by most of a screen, keeping a little of the old view for context.</summary>
        public void PageUp() => ScrollTo(_offset.X, _offset.Y - (_viewport.Height * 0.9));

        /// <summary>Scrolls down by most of a screen, keeping a little of the old view for context.</summary>
        public void PageDown() => ScrollTo(_offset.X, _offset.Y + (_viewport.Height * 0.9));

        /// <summary>Scrolls sideways to an offset in view units, as the horizontal scroll bar does.</summary>
        public void SetHorizontalOffset(double offset) => ScrollTo(offset, _offset.Y);

        /// <summary>Scrolls up or down to an offset in view units, as the vertical scroll bar does.</summary>
        public void SetVerticalOffset(double offset) => ScrollTo(_offset.X, offset);

        /// <summary>
        /// Draws the visible pages from the cached renders (the preview, then the sharp part on top), their overlays,
        /// and the gesture in progress.
        /// </summary>
        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
            if (_session is null || _layout is null)
            {
                return;
            }

            var scaling = _scaling;
            foreach (var index in _layout.VisiblePages(_offset.Y, _offset.Y + _viewport.Height))
            {
                var rect = _layout.PageRect(index);
                var screen = new Rect(Snap(rect.X - _offset.X, scaling), Snap(rect.Y - _offset.Y, scaling), rect.Width, rect.Height);
                context.DrawRectangle(ShadowBrush, null, screen.Translate(new Vector(2, 2)));
                context.DrawRectangle(Brushes.White, PageBorderPen, screen);
                if (_bitmaps.TryGetValue(index, out var entry))
                {
                    if (entry.Preview is { } preview)
                    {
                        context.DrawImage(preview, new Rect(preview.Size), screen);
                    }

                    if (entry.Detail is { } detail && entry.DetailScale > 0)
                    {
                        var k = _layout.Scale / entry.DetailScale;
                        var d = entry.DetailRect;
                        context.DrawImage(detail, new Rect(detail.Size), new Rect(screen.X + (d.X * k), screen.Y + (d.Y * k), d.Width * k, d.Height * k));
                    }
                }

                DrawOverlays(context, index, screen.TopLeft);
            }

            DrawGesture(context);
        }

        /// <summary>Takes all the space offered; the viewer scrolls its own content, so it never sizes to the pages.</summary>
        protected override Size MeasureOverride(Size availableSize) =>
            new(double.IsInfinity(availableSize.Width) ? 800 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 600 : availableSize.Height);

        /// <summary>Lays the pages out again when the viewport size changes, which also refits a fit zoom.</summary>
        protected override Size ArrangeOverride(Size finalSize)
        {
            if (finalSize != _viewport)
            {
                _viewport = finalSize;
                RebuildLayout(new Point(0, 0));
            }

            return finalSize;
        }

        /// <summary>Follows the window's screen scaling, so pages render sharp on high-DPI screens.</summary>
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _topLevel = TopLevel.GetTopLevel(this);
            if (_topLevel is not null)
            {
                _scaling = _topLevel.RenderScaling;
                _topLevel.ScalingChanged += OnScalingChanged;
            }
        }

        /// <summary>Stops following the window's screen scaling.</summary>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            if (_topLevel is not null)
            {
                _topLevel.ScalingChanged -= OnScalingChanged;
                _topLevel = null;
            }

            base.OnDetachedFromVisualTree(e);
        }

        /// <summary>
        /// Starts a pan (middle button, the hand tool or Space held), a form field press, or a press for the current
        /// tool. Clicking outside the pages clears the selection.
        /// </summary>
        protected override async void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            _modifiers = e.KeyModifiers;
            var point = e.GetCurrentPoint(this);
            var position = point.Position;
            if (point.Properties.IsMiddleButtonPressed)
            {
                Focus();
                StartPan(position, e.Pointer);
                e.Handled = true;
                return;
            }

            if (!point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            Focus();
            e.Handled = true;
            var clickCount = e.ClickCount;
            if (_tool == EditorTool.Hand || _spaceDown)
            {
                StartPan(position, e.Pointer);
                return;
            }

            if (_session is not { } session || !TryHitPage(position, clickCount, out var press))
            {
                KillFormFocus();
                ClearSelection();
                SelectAnnotation(null);
                return;
            }

            e.Pointer.Capture(this);
            if (_tool != EditorTool.Select || !session.Document.HasForm)
            {
                KillFormFocus();
                BeginPress(press);
                return;
            }

            // Ask PDFium whether a form field is under the pointer before deciding what the press does. A quick click
            // can release before the answer arrives, so the release is held until then.
            var serial = ++_pressSerial;
            _resolvingPress = true;
            _pendingRelease = null;
            bool isField;
            try
            {
                isField = await session.Document.HasFormFieldAtAsync(press.PageIndex, press.Pdf);
            }
            catch (Exception ex) when (ex is PdfOperationException or ObjectDisposedException or InvalidOperationException)
            {
                isField = false;
            }

            if (serial != _pressSerial || !ReferenceEquals(session, _session))
            {
                return;
            }

            _resolvingPress = false;
            if (isField)
            {
                FormPress(press, clickCount);
            }
            else
            {
                KillFormFocus();
                BeginPress(press);
            }

            if (_pendingRelease is { } release)
            {
                _pendingRelease = null;
                EndPress(release, e.Pointer);
            }
        }

        /// <summary>
        /// Pans, drag-selects in a form field, resizes, draws ink or extends the text selection while a button is
        /// down; otherwise updates the cursor for what is under the pointer.
        /// </summary>
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            _modifiers = e.KeyModifiers;
            var point = e.GetCurrentPoint(this);
            var position = point.Position;
            if (_panning)
            {
                ScrollTo(_panStartOffset.X - (position.X - _panStart.X), _panStartOffset.Y - (position.Y - _panStart.Y));
                return;
            }

            if (_formPressed && point.Properties.IsLeftButtonPressed && _session is { } session)
            {
                // Drag-selecting text inside a field. Skip moves while PDFium is still busy so they don't pile up.
                if (_formOpsPending <= 1)
                {
                    var page = _formPage;
                    var pdf = ToPdf(page, ToLocal(position, page));
                    var modifiers = Modifiers();
                    RunForm(() => session.Document.FormMouseAsync(page, FormMouseAction.Move, pdf, modifiers), page);
                }

                return;
            }

            if (_press is { } press && point.Properties.IsLeftButtonPressed)
            {
                var local = ToLocal(position, press.PageIndex);
                if (!_dragged && Distance(local, press.Local) < DragThreshold)
                {
                    return;
                }

                _dragged = true;
                _dragLocal = local;
                if (_reshapeHandle >= 0)
                {
                    _reshapeRect = ReshapedRect(press.Local, local);
                    InvalidateVisual();
                    return;
                }

                if (_tool == EditorTool.Draw && _ink is not null && _inkLocal is not null)
                {
                    foreach (var intermediate in e.GetIntermediatePoints(this))
                    {
                        var p = ToLocal(intermediate.Position, press.PageIndex);
                        _ink.Add(ToPdf(press.PageIndex, p));
                        _inkLocal.Add(p);
                    }
                }
                else if (IsTextTool(_tool) && _pressLink is null)
                {
                    UpdateTextSelection(press, local);
                }

                InvalidateVisual();
                return;
            }

            UpdateCursor(position);
        }

        /// <summary>
        /// Finishes the press. If the press is still waiting to learn whether a form field is under it, the release
        /// is held until it knows.
        /// </summary>
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            _modifiers = e.KeyModifiers;
            if (e.InitialPressMouseButton is not (MouseButton.Left or MouseButton.Middle))
            {
                return;
            }

            e.Handled = true;
            var position = e.GetPosition(this);
            if (_resolvingPress)
            {
                _pendingRelease = position;
                return;
            }

            EndPress(position, e.Pointer);
        }

        /// <summary>Stops panning when the pointer is no longer captured.</summary>
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            _panning = false;
        }

        /// <summary>Scrolls with the wheel (sideways with Shift) and zooms around the pointer with Ctrl.</summary>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                if (e.Delta.Y != 0)
                {
                    SetZoom(_zoom * Math.Pow(1.1, e.Delta.Y), e.GetPosition(this));
                }

                e.Handled = true;
                return;
            }

            var dx = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? e.Delta.Y : e.Delta.X;
            var dy = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 0 : e.Delta.Y;
            ScrollTo(_offset.X - (dx * WheelStep), _offset.Y - (dy * WheelStep));
            e.Handled = true;
        }

        /// <summary>
        /// Sends keys to a focused form field first; otherwise handles Space to pan, Delete for the selected item or
        /// comment, Escape to cancel, and the arrow and page keys to scroll.
        /// </summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            _modifiers = e.KeyModifiers;
            var key = e.Key;
            if (_formFocused && _session is { } session)
            {
                var virtualKey = FormKeys.VirtualKey(key);
                if (virtualKey != 0 && (e.KeyModifiers & (KeyModifiers.Alt | KeyModifiers.Meta)) == 0)
                {
                    ForwardFormKey(key, virtualKey);
                    e.Handled = true;
                    return;
                }

                if (key == Key.V && e.KeyModifiers == KeyModifiers.Control)
                {
                    _ = PasteIntoFieldAsync(session);
                    e.Handled = true;
                    return;
                }

                if (key == Key.Escape)
                {
                    KillFormFocus();
                    e.Handled = true;
                    return;
                }
            }

            if (key == Key.Space && !_formFocused)
            {
                _spaceDown = true;
                e.Handled = true;
                return;
            }

            if (key == Key.Delete && _tool == EditorTool.EditContent && _selectedContent is { } content)
            {
                ContentDeleteRequested?.Invoke(this, content);
                e.Handled = true;
                return;
            }

            if (key == Key.Delete && _selectedAnnotation is not null)
            {
                DeleteRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }

            if (key == Key.Escape && (_press is not null || _selection is not null || _selectedAnnotation is not null || _selectedContent is not null))
            {
                CancelGesture();
                ClearSelection();
                SelectAnnotation(null);
                _selectedContent = null;
                e.Handled = true;
                return;
            }

            Action? scroll = key switch
            {
                Key.Up => LineUp,
                Key.Down => LineDown,
                Key.Left => LineLeft,
                Key.Right => LineRight,
                Key.PageUp => PageUp,
                Key.PageDown => PageDown,
                _ => null,
            };
            if (scroll is not null && e.KeyModifiers == KeyModifiers.None)
            {
                scroll();
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }

        /// <summary>Ends the temporary pan that holding Space starts.</summary>
        protected override void OnKeyUp(KeyEventArgs e)
        {
            _modifiers = e.KeyModifiers;
            if (e.Key == Key.Space)
            {
                _spaceDown = false;
            }

            base.OnKeyUp(e);
        }

        /// <summary>Sends typed characters to the focused form field, if there is one.</summary>
        protected override void OnTextInput(TextInputEventArgs e)
        {
            if (_formFocused && _session is { } session && !string.IsNullOrEmpty(e.Text) && !char.IsControl(e.Text[0]))
            {
                var page = _formPage;
                var text = e.Text;
                RunForm(() => session.Document.FormTextAsync(page, text, FormKeyModifiers.None), page);
                session.NoteFormTyping();
                e.Handled = true;
                return;
            }

            base.OnTextInput(e);
        }

        private static double Snap(double value, double scaling) => Math.Round(value * scaling) / scaling;

        private static double Distance(Point a, Point b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

        private static bool IsTextTool(EditorTool tool) =>
            tool is EditorTool.Select or EditorTool.Highlight or EditorTool.Underline or EditorTool.StrikeOut;

        private static Color ToColor(MarkupColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

        private static TextRange LineAt(PageText text, int index)
        {
            var start = index;
            while (start > 0 && text.Text[start - 1] is not '\n' and not '\r')
            {
                start--;
            }

            var end = index;
            while (end < text.Text.Length && text.Text[end] is not '\n' and not '\r')
            {
                end++;
            }

            return new TextRange(text.PageIndex, start, end);
        }

        private FormKeyModifiers Modifiers()
        {
            var modifiers = FormKeyModifiers.None;
            if (_modifiers.HasFlag(KeyModifiers.Shift))
            {
                modifiers |= FormKeyModifiers.Shift;
            }

            if (_modifiers.HasFlag(KeyModifiers.Control))
            {
                modifiers |= FormKeyModifiers.Control;
            }

            if (_modifiers.HasFlag(KeyModifiers.Alt))
            {
                modifiers |= FormKeyModifiers.Alt;
            }

            return modifiers;
        }

        private void OnScalingChanged(object? sender, EventArgs e)
        {
            _scaling = _topLevel?.RenderScaling ?? 1;
            foreach (var entry in _bitmaps.Values)
            {
                entry.DetailVersion = -1;
            }

            ScheduleRender();
        }

        private void OnDocumentChanged(object? sender, DocumentChange change)
        {
            _links.Clear();
            _linksRequested.Clear();
            if (change == DocumentChange.Structure)
            {
                ClearBitmaps();
                _selection = null;
                _hits = Array.Empty<SearchHit>();
                _redactions.RemoveAll(r => _session is null || r.PageIndex >= _session.Pages.Count);
                RebuildLayout(new Point(0, 0));
            }
            else
            {
                InvalidateVisual();
                ScheduleRender();
            }
        }

        private void ClearBitmaps()
        {
            foreach (var entry in _bitmaps.Values)
            {
                entry.Dispose();
            }

            _bitmaps.Clear();
        }

        /// <summary>
        /// Lays the pages out again (new zoom, size, view mode or pages) and keeps the point under
        /// <paramref name="anchor"/> where it was.
        /// </summary>
        private void RebuildLayout(Point anchor)
        {
            if (_session is null || _viewport.Width <= 0 || _viewport.Height <= 0)
            {
                return;
            }

            var pages = _session.Pages;
            if (pages.Count == 0)
            {
                return;
            }

            var anchorPage = Math.Clamp(_currentPage, 0, pages.Count - 1);
            var anchorPoints = new Point(0, -Gap / (_layout?.Scale ?? PageTransform.DipsPerPoint));
            if (_layout is not null && _layout.PageCount > 0)
            {
                var content = new Point(anchor.X + _offset.X, anchor.Y + _offset.Y);
                var hit = _layout.PageAt(content.X, content.Y);
                var oldPage = hit >= 0 ? hit : _layout.CurrentPage(_offset.Y, _offset.Y + _viewport.Height);
                var oldRect = _layout.PageRect(oldPage);
                anchorPoints = new Point((content.X - oldRect.X) / _layout.Scale, (content.Y - oldRect.Y) / _layout.Scale);
                anchorPage = Math.Min(oldPage, pages.Count - 1);
            }

            var oldZoom = _zoom;
            if (_zoomMode == ZoomMode.FitWidth)
            {
                _zoom = ZoomCalculator.FitWidth(pages, _viewMode, _viewport.Width, Gap);
            }
            else if (_zoomMode == ZoomMode.FitPage)
            {
                _zoom = ZoomCalculator.FitPage(pages[anchorPage], _viewMode, _viewport.Width, _viewport.Height, Gap);
            }

            _layout = PageLayout.Create(pages, _zoom * PageTransform.DipsPerPoint, _viewport.Width, _viewMode, Gap);
            var rect = _layout.PageRect(anchorPage);
            _offset = new Vector(rect.X + (anchorPoints.X * _layout.Scale) - anchor.X, rect.Y + (anchorPoints.Y * _layout.Scale) - anchor.Y);
            ClampOffset();
            ScrollChanged?.Invoke(this, EventArgs.Empty);
            if (Math.Abs(oldZoom - _zoom) > 1e-9)
            {
                ZoomChanged?.Invoke(this, EventArgs.Empty);
            }

            _pinnedPage = -1;
            UpdateCurrentPage();
            InvalidateVisual();
            ScheduleRender();
        }

        private void ScrollTo(double x, double y)
        {
            var old = _offset;
            _offset = new Vector(x, y);
            ClampOffset();
            if (_offset == old)
            {
                return;
            }

            _pinnedPage = -1;
            ScrollChanged?.Invoke(this, EventArgs.Empty);
            UpdateCurrentPage();
            InvalidateVisual();
            ScheduleRender();
        }

        private void ClampOffset()
        {
            var maxX = Math.Max(0, ExtentWidth - _viewport.Width);
            var maxY = Math.Max(0, ExtentHeight - _viewport.Height);
            _offset = new Vector(Math.Clamp(_offset.X, 0, maxX), Math.Clamp(_offset.Y, 0, maxY));
        }

        private void UpdateCurrentPage()
        {
            if (_layout is null || _layout.PageCount == 0 || _pinnedPage >= 0)
            {
                return;
            }

            SetCurrentPage(_layout.CurrentPage(_offset.Y, _offset.Y + _viewport.Height));
        }

        private void SetCurrentPage(int page)
        {
            if (page != _currentPage)
            {
                _currentPage = page;
                CurrentPageChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void ScheduleRender()
        {
            if (_rendering)
            {
                _renderAgain = true;
                return;
            }

            _rendering = true;
            Dispatcher.UIThread.Post(() => _ = RenderLoopAsync(), DispatcherPriority.Background);
        }

        private async Task RenderLoopAsync()
        {
            try
            {
                do
                {
                    _renderAgain = false;
                    await RenderVisibleAsync();
                }
                while (_renderAgain);
            }
            catch (Exception ex) when (ex is PdfOperationException or ObjectDisposedException or InvalidOperationException)
            {
                // The document was closed or replaced while a page was rendering; the next change renders again.
            }
            finally
            {
                _rendering = false;
            }
        }

        private async Task RenderVisibleAsync()
        {
            var session = _session;
            var layout = _layout;
            if (session is null || layout is null || _viewport.Height <= 0)
            {
                return;
            }

            var scaling = _scaling;
            var visible = layout.VisiblePages(_offset.Y, _offset.Y + _viewport.Height);
            if (visible.Count == 0)
            {
                return;
            }

            Evict(visible[0], visible[^1]);

            // Quick previews first so every visible page shows something, then the sharp parts.
            foreach (var index in visible)
            {
                if (!IsCurrent(session, layout))
                {
                    _renderAgain = true;
                    return;
                }

                _ = session.GetTextAsync(index);
                EnsureLinks(session, index);
                var version = session.Version;
                var entry = Entry(index);
                if (entry.Preview is not null && entry.PreviewVersion == version)
                {
                    continue;
                }

                var info = session.Pages[index];
                var ppp = Math.Min(layout.Scale * scaling, PreviewMaxPixels / Math.Max(info.DisplayWidth, info.DisplayHeight));
                var (width, height) = PdfiumDocument.PixelSize(info, ppp);
                var pixels = await session.Document.RenderAsync(index, ppp, new PixelRegion(0, 0, width, height), new PdfRenderOptions());
                if (!IsCurrent(session, layout) || session.Version != version || !_bitmaps.ContainsKey(index))
                {
                    _renderAgain = true;
                    return;
                }

                entry.Preview = BitmapConversion.ToBitmap(pixels);
                entry.PreviewVersion = version;
                InvalidateVisual();
            }

            foreach (var index in visible)
            {
                if (!IsCurrent(session, layout))
                {
                    _renderAgain = true;
                    return;
                }

                await RenderDetailAsync(session, layout, index, scaling);
            }
        }

        private async Task RenderDetailAsync(PdfDocumentSession session, PageLayout layout, int index, double scaling)
        {
            var rect = layout.PageRect(index);
            var onScreen = new Rect(rect.X - _offset.X, rect.Y - _offset.Y, rect.Width, rect.Height);
            var shown = onScreen.Intersect(new Rect(0, 0, _viewport.Width, _viewport.Height));
            if (shown.Width <= 0 || shown.Height <= 0)
            {
                return;
            }

            shown = shown.Translate(new Vector(-onScreen.X, -onScreen.Y));
            var version = session.Version;
            var entry = Entry(index);
            if (entry.Detail is not null && entry.DetailVersion == version && Math.Abs(entry.DetailScale - layout.Scale) < 1e-9 && entry.DetailRect.Contains(shown))
            {
                return;
            }

            var info = session.Pages[index];
            var ppp = layout.Scale * scaling;
            var (fullWidth, fullHeight) = PdfiumDocument.PixelSize(info, ppp);
            int x0, y0, x1, y1;
            if (fullWidth <= MaxRenderPixels && fullHeight <= MaxRenderPixels && (long)fullWidth * fullHeight <= WholePageMaxPixels)
            {
                (x0, y0, x1, y1) = (0, 0, fullWidth, fullHeight);
            }
            else
            {
                // Render the part in view plus a margin for scrolling, no larger than the render limit.
                var wanted = shown.Inflate(new Thickness(_viewport.Width / 4, _viewport.Height / 4)).Intersect(new Rect(0, 0, rect.Width, rect.Height));
                var maxDips = MaxRenderPixels / scaling;
                if (wanted.Width > maxDips)
                {
                    wanted = new Rect(shown.X + (shown.Width / 2) - (maxDips / 2), wanted.Y, maxDips, wanted.Height);
                }

                if (wanted.Height > maxDips)
                {
                    wanted = new Rect(wanted.X, shown.Y + (shown.Height / 2) - (maxDips / 2), wanted.Width, maxDips);
                }

                x0 = Math.Max(0, (int)Math.Floor(wanted.X * scaling));
                y0 = Math.Max(0, (int)Math.Floor(wanted.Y * scaling));
                x1 = Math.Min(fullWidth, (int)Math.Ceiling(wanted.Right * scaling));
                y1 = Math.Min(fullHeight, (int)Math.Ceiling(wanted.Bottom * scaling));
            }

            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }

            var pixels = await session.Document.RenderAsync(index, ppp, new PixelRegion(x0, y0, x1 - x0, y1 - y0), new PdfRenderOptions());
            if (!IsCurrent(session, layout) || session.Version != version || !_bitmaps.ContainsKey(index))
            {
                _renderAgain = true;
                return;
            }

            entry.Detail = BitmapConversion.ToBitmap(pixels);
            entry.DetailRect = new Rect(x0 / scaling, y0 / scaling, (x1 - x0) / scaling, (y1 - y0) / scaling);
            entry.DetailScale = layout.Scale;
            entry.DetailVersion = version;
            InvalidateVisual();
        }

        private bool IsCurrent(PdfDocumentSession session, PageLayout layout) =>
            ReferenceEquals(session, _session) && ReferenceEquals(layout, _layout);

        private PageBitmaps Entry(int index)
        {
            if (!_bitmaps.TryGetValue(index, out var entry))
            {
                entry = new PageBitmaps();
                _bitmaps[index] = entry;
            }

            return entry;
        }

        /// <summary>Keeps sharp renders only for visible pages and previews for nearby ones, to bound memory.</summary>
        private void Evict(int first, int last)
        {
            foreach (var (index, entry) in _bitmaps.ToArray())
            {
                if (index < first - KeepPreviewPages || index > last + KeepPreviewPages)
                {
                    entry.Dispose();
                    _bitmaps.Remove(index);
                }
                else if (index < first || index > last)
                {
                    entry.Detail = null;
                    entry.DetailVersion = -1;
                }
            }
        }

        private async void EnsureLinks(PdfDocumentSession session, int index)
        {
            if (!_linksRequested.Add(index))
            {
                return;
            }

            var version = session.Version;
            try
            {
                var links = await new PdfNavigationReader(session.Document).GetLinksAsync(index);
                if (ReferenceEquals(session, _session) && session.Version == version)
                {
                    _links[index] = links;
                }
            }
            catch (Exception ex) when (ex is PdfOperationException or ObjectDisposedException or InvalidOperationException)
            {
                // Links are a convenience; a page whose links can't be read just has none.
            }
        }

        private void DrawOverlays(DrawingContext context, int index, Point origin)
        {
            var session = _session!;
            var info = session.Pages[index];
            var scale = _layout!.Scale;
            Rect ToScreen(PdfRect area)
            {
                var view = PageTransform.ToView(info, area, scale);
                return new Rect(origin.X + view.X, origin.Y + view.Y, view.Width, view.Height);
            }

            for (var i = 0; i < _hits.Count; i++)
            {
                if (_hits[i].Range.PageIndex != index)
                {
                    continue;
                }

                foreach (var rect in _hits[i].Rects)
                {
                    context.DrawRectangle(i == _currentHit ? CurrentHitBrush : HitBrush, null, ToScreen(rect));
                }
            }

            if (_selection is { IsEmpty: false } selection && selection.PageIndex == index && session.TryGetText(index, out var text))
            {
                foreach (var rect in TextGeometry.LineRects(text, selection.Start, selection.End))
                {
                    context.DrawRectangle(SelectionBrush, null, ToScreen(rect));
                }
            }

            foreach (var redaction in _redactions)
            {
                if (redaction.PageIndex == index)
                {
                    context.DrawRectangle(RedactionFill, RedactionPen, ToScreen(redaction.Rect));
                }
            }

            if (_tool == EditorTool.EditContent)
            {
                foreach (var item in _contentItems)
                {
                    if (item.PageIndex != index)
                    {
                        continue;
                    }

                    if (item.Equals(_selectedContent))
                    {
                        var box = _reshapeHandle >= 0 ? _reshapeRect.Translate(new Vector(origin.X, origin.Y)) : ToScreen(item.Bounds);
                        context.DrawRectangle(null, AnnotationPen, box);
                        foreach (var corner in Corners(box))
                        {
                            context.DrawRectangle(HandleFill, HandlePen, HandleRect(corner));
                        }
                    }
                    else
                    {
                        context.DrawRectangle(null, ContentPen, ToScreen(item.Bounds).Inflate(1));
                    }
                }
            }

            if (_selectedAnnotation is { } annotation && annotation.PageIndex == index)
            {
                if (annotation.Subtype == StampSubtype)
                {
                    var box = _reshapeHandle >= 0 ? _reshapeRect.Translate(new Vector(origin.X, origin.Y)) : ToScreen(annotation.Rect);
                    context.DrawRectangle(null, AnnotationPen, box);
                    foreach (var corner in Corners(box))
                    {
                        context.DrawRectangle(HandleFill, HandlePen, HandleRect(corner));
                    }
                }
                else
                {
                    context.DrawRectangle(null, AnnotationPen, ToScreen(annotation.Rect).Inflate(3));
                }
            }
        }

        private static Point[] Corners(Rect r) => new[] { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft };

        private static Rect HandleRect(Point corner) => new(corner.X - (HandleSize / 2), corner.Y - (HandleSize / 2), HandleSize, HandleSize);

        /// <summary>The selected stamp's rectangle in page-local view coordinates, if it is on this page.</summary>
        private Rect? SelectedStampRect(int pageIndex)
        {
            if (_tool == EditorTool.EditContent)
            {
                if (_selectedContent is not { } content || content.PageIndex != pageIndex || _session is null || _layout is null)
                {
                    return null;
                }

                var box = PageTransform.ToView(_session.Pages[pageIndex], content.Bounds, _layout.Scale);
                return new Rect(box.X, box.Y, box.Width, box.Height);
            }

            if (_selectedAnnotation is not { Subtype: StampSubtype } stamp || stamp.PageIndex != pageIndex || _session is null || _layout is null)
            {
                return null;
            }

            var view = PageTransform.ToView(_session.Pages[pageIndex], stamp.Rect, _layout.Scale);
            return new Rect(view.X, view.Y, view.Width, view.Height);
        }

        /// <summary>Which handle of the selected stamp is under a page-local point: 0-3 a corner, 4 the body, -1 none.</summary>
        private int StampHandleAt(int pageIndex, Point local)
        {
            if (SelectedStampRect(pageIndex) is not { } rect)
            {
                return -1;
            }

            var corners = Corners(rect);
            for (var i = 0; i < corners.Length; i++)
            {
                if (HandleRect(corners[i]).Inflate(3).Contains(local))
                {
                    return i;
                }
            }

            return rect.Contains(local) ? MoveHandle : -1;
        }

        /// <summary>
        /// The stamp's rectangle while a handle is dragged: the body moves it; a corner resizes it about the opposite
        /// corner, keeping its proportions so a signature never looks stretched.
        /// </summary>
        private Rect ReshapedRect(Point start, Point local)
        {
            var r = _reshapeStart;
            if (_reshapeHandle == MoveHandle)
            {
                return r.Translate(local - start);
            }

            var anchor = Corners(r)[(_reshapeHandle + 2) % 4];
            var aspect = r.Height / Math.Max(1e-6, r.Width);
            var width = Math.Max(MinStampSize, Math.Max(Math.Abs(local.X - anchor.X), Math.Abs(local.Y - anchor.Y) / aspect));
            var height = width * aspect;
            if (height < MinStampSize)
            {
                height = MinStampSize;
                width = height / aspect;
            }

            var left = _reshapeHandle is 0 or 3 ? anchor.X - width : anchor.X;
            var top = _reshapeHandle is 0 or 1 ? anchor.Y - height : anchor.Y;
            return new Rect(left, top, width, height);
        }

        private void DrawGesture(DrawingContext context)
        {
            if (_press is not { } press || !_dragged || _layout is null || press.PageIndex >= _layout.PageCount)
            {
                return;
            }

            var page = _layout.PageRect(press.PageIndex);
            var origin = new Vector(page.X - _offset.X, page.Y - _offset.Y);
            var a = press.Local + origin;
            var b = _dragLocal + origin;
            var shapePen = new Pen(new SolidColorBrush(ToColor(ShapeColor)), 2);
            switch (_tool)
            {
                case EditorTool.Rectangle:
                case EditorTool.Image:
                case EditorTool.Signature:
                case EditorTool.TextBox:
                case EditorTool.Cloud:
                case EditorTool.Stamp:
                case EditorTool.FormField:
                    context.DrawRectangle(null, shapePen, new Rect(a, b).Normalize());
                    break;
                case EditorTool.Redact:
                    context.DrawRectangle(RedactionFill, RedactionPen, new Rect(a, b).Normalize());
                    break;
                case EditorTool.Ellipse:
                    var box = new Rect(a, b).Normalize();
                    context.DrawEllipse(null, shapePen, box.Center, box.Width / 2, box.Height / 2);
                    break;
                case EditorTool.Line:
                case EditorTool.Arrow:
                case EditorTool.Callout:
                    context.DrawLine(shapePen, a, b);
                    break;
                case EditorTool.Draw when _inkLocal is { Count: > 1 }:
                    var inkPen = new Pen(new SolidColorBrush(ToColor(InkColor)), Math.Max(1, InkWidth * _layout.Scale), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                    var geometry = new StreamGeometry();
                    using (var figure = geometry.Open())
                    {
                        figure.BeginFigure(_inkLocal[0] + origin, false);
                        for (var i = 1; i < _inkLocal.Count; i++)
                        {
                            figure.LineTo(_inkLocal[i] + origin);
                        }

                        figure.EndFigure(false);
                    }

                    context.DrawGeometry(null, inkPen, geometry);
                    break;
            }
        }

        private bool TryHitPage(Point position, int clickCount, out PagePress press)
        {
            press = null!;
            if (_layout is null || _session is null)
            {
                return false;
            }

            var index = _layout.PageAt(position.X + _offset.X, position.Y + _offset.Y);
            if (index < 0 || index >= _session.Pages.Count)
            {
                return false;
            }

            var local = ToLocal(position, index);
            press = new PagePress(index, local, ToPdf(index, local), clickCount);
            return true;
        }

        private Point ToLocal(Point position, int pageIndex)
        {
            var rect = _layout!.PageRect(pageIndex);
            return new Point(position.X + _offset.X - rect.X, position.Y + _offset.Y - rect.Y);
        }

        private PdfPoint ToPdf(int pageIndex, Point local) =>
            PageTransform.ToPdf(_session!.Pages[pageIndex], new ViewPoint(local.X, local.Y), _layout!.Scale);

        private void StartPan(Point position, IPointer pointer)
        {
            _panning = true;
            _panStart = position;
            _panStartOffset = _offset;
            pointer.Capture(this);
            Cursor = MoveCursor;
        }

        private void FormPress(PagePress press, int clickCount)
        {
            var session = _session!;
            _formFocused = true;
            _formPressed = true;
            _formPage = press.PageIndex;
            ClearSelection();
            SelectAnnotation(null);
            var modifiers = Modifiers();
            RunForm(
                async () =>
                {
                    await session.BeginFormInteractionAsync();
                    await session.Document.FormMouseAsync(press.PageIndex, clickCount == 2 ? FormMouseAction.DoubleClick : FormMouseAction.Down, press.Pdf, modifiers);
                },
                press.PageIndex);
        }

        private void ForwardFormKey(Key key, int virtualKey)
        {
            if (_session is not { } session)
            {
                return;
            }

            var page = _formPage;
            var modifiers = Modifiers();
            RunForm(() => session.Document.FormKeyAsync(page, virtualKey, modifiers), page);
            if (key is Key.Back or Key.Delete or Key.Return)
            {
                session.NoteFormTyping();
            }
        }

        private async Task PasteIntoFieldAsync(PdfDocumentSession session)
        {
            if (_topLevel?.Clipboard is not { } clipboard || await clipboard.TryGetTextAsync() is not { Length: > 0 } text)
            {
                return;
            }

            var page = _formPage;
            RunForm(() => session.Document.FormTextAsync(page, text, FormKeyModifiers.None), page);
            session.NoteFormTyping();
        }

        /// <summary>Queues a form event so events reach PDFium in the order they happened.</summary>
        private void RunForm(Func<Task> operation, int pageIndex)
        {
            _formOpsPending++;
            _formChain = RunFormAsync(_formChain, operation, pageIndex);
        }

        private async Task RunFormAsync(Task previous, Func<Task> operation, int pageIndex)
        {
            await previous;
            try
            {
                await operation();
                _session?.CheckFormCommitted();
                if (pageIndex >= 0)
                {
                    InvalidatePage(pageIndex);
                }
            }
            catch (Exception ex) when (ex is PdfOperationException or ObjectDisposedException or InvalidOperationException)
            {
                OperationFailed?.Invoke(this, ex);
            }
            finally
            {
                _formOpsPending--;
            }
        }

        private void BeginPress(PagePress press)
        {
            _press = press;
            _dragLocal = press.Local;
            _dragged = false;
            _pressLink = null;
            switch (_tool)
            {
                case EditorTool.Select:
                    var handle = StampHandleAt(press.PageIndex, press.Local);
                    if (handle >= 0 && SelectedStampRect(press.PageIndex) is { } stampRect)
                    {
                        _reshapeHandle = handle;
                        _reshapeStart = stampRect;
                        _reshapeRect = stampRect;
                        ClearSelection();
                        return;
                    }

                    var annotation = _annotations.LastOrDefault(a => a.PageIndex == press.PageIndex && a.Rect.Inflate(2).Contains(press.Pdf));
                    if (annotation is not null)
                    {
                        SelectAnnotation(annotation);
                        ClearSelection();
                        if (press.ClickCount == 2)
                        {
                            AnnotationActivated?.Invoke(this, annotation);
                        }
                        else if (annotation.Subtype == StampSubtype && SelectedStampRect(press.PageIndex) is { } body)
                        {
                            // A stamp can be dragged to a new place straight away.
                            _reshapeHandle = MoveHandle;
                            _reshapeStart = body;
                            _reshapeRect = body;
                            return;
                        }

                        _press = null;
                        return;
                    }

                    SelectAnnotation(null);
                    _pressLink = HitLink(press.PageIndex, press.Pdf);
                    if (_pressLink is null)
                    {
                        StartTextSelection(press);
                    }

                    break;
                case EditorTool.Highlight:
                case EditorTool.Underline:
                case EditorTool.StrikeOut:
                    StartTextSelection(press);
                    break;
                case EditorTool.EditContent:
                    BeginContentPress(press);
                    break;
                case EditorTool.Draw:
                    _ink = new List<PdfPoint> { press.Pdf };
                    _inkLocal = new List<Point> { press.Local };
                    break;
            }
        }

        private void StartTextSelection(PagePress press)
        {
            if (press.ClickCount >= 2 && _session!.TryGetText(press.PageIndex, out var text) && text.Chars.Count > 0)
            {
                var index = TextGeometry.NearestChar(text, press.Pdf);
                _selection = press.ClickCount >= 3 ? LineAt(text, index) : TextGeometry.WordAt(text, index);
                SelectionChanged?.Invoke(this, EventArgs.Empty);
                InvalidateVisual();
                return;
            }

            ClearSelection();
        }

        private void UpdateTextSelection(PagePress press, Point local)
        {
            if (!_session!.TryGetText(press.PageIndex, out var text))
            {
                return;
            }

            _selection = TextGeometry.SelectionBetween(text, press.Pdf, ToPdf(press.PageIndex, local));
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private PageLink? HitLink(int pageIndex, PdfPoint point) =>
            _links.TryGetValue(pageIndex, out var links) ? links.LastOrDefault(l => l.Rect.Contains(point)) : null;

        private void EndPress(Point position, IPointer pointer)
        {
            pointer.Capture(null);
            if (_panning)
            {
                _panning = false;
                UpdateCursor(position);
                return;
            }

            if (_formPressed && _session is { } formSession)
            {
                _formPressed = false;
                var page = _formPage;
                var pdf = ToPdf(page, ToLocal(position, page));
                var modifiers = Modifiers();
                RunForm(() => formSession.Document.FormMouseAsync(page, FormMouseAction.Up, pdf, modifiers), page);
                return;
            }

            var press = _press;
            _press = null;
            if (press is null || _session is null || _layout is null || press.PageIndex >= _session.Pages.Count)
            {
                return;
            }

            var local = ToLocal(position, press.PageIndex);
            var scale = _layout.Scale;
            if (_reshapeHandle >= 0)
            {
                var reshaped = _reshapeRect;
                _reshapeHandle = -1;
                _dragged = false;
                if (reshaped != _reshapeStart && _tool == EditorTool.EditContent && _selectedContent is { } content)
                {
                    var info = _session.Pages[press.PageIndex];
                    ContentReshaped?.Invoke(this, (content, PageTransform.ToPdf(info, new ViewRect(reshaped.X, reshaped.Y, reshaped.Width, reshaped.Height), scale)));
                }
                else if (reshaped != _reshapeStart && _selectedAnnotation is { } stamp)
                {
                    var info = _session.Pages[press.PageIndex];
                    var pdf = PageTransform.ToPdf(info, new ViewRect(reshaped.X, reshaped.Y, reshaped.Width, reshaped.Height), scale);
                    StampReshaped?.Invoke(this, new StampReshape(stamp, pdf));
                }

                InvalidateVisual();
                return;
            }

            var pointGesture = new ToolGesture(_tool, press.PageIndex)
            {
                Start = press.Pdf,
                End = press.Pdf,
                DisplayRect = new ViewRect(press.Local.X / scale, press.Local.Y / scale, 0, 0),
            };
            switch (_tool)
            {
                case EditorTool.Select:
                    if (!_dragged && _pressLink is { } link)
                    {
                        LinkActivated?.Invoke(this, link);
                    }
                    else if (!_dragged && press.ClickCount < 2)
                    {
                        ClearSelection();
                    }

                    break;
                case EditorTool.Highlight:
                case EditorTool.Underline:
                case EditorTool.StrikeOut:
                    if (_selection is { IsEmpty: false } selection && _session.TryGetText(selection.PageIndex, out var text))
                    {
                        var gesture = new ToolGesture(_tool, selection.PageIndex)
                        {
                            LineRects = TextGeometry.LineRects(text, selection.Start, selection.End),
                            Text = TextGeometry.Extract(text, selection),
                        };
                        ClearSelection();
                        Gesture?.Invoke(this, gesture);
                    }

                    break;
                case EditorTool.Draw:
                    if (_ink is { Count: >= 2 } ink)
                    {
                        Gesture?.Invoke(this, new ToolGesture(_tool, press.PageIndex) { Points = ink.ToArray() });
                    }

                    _ink = null;
                    _inkLocal = null;
                    break;
                case EditorTool.Note:
                case EditorTool.AddText:
                    Gesture?.Invoke(this, pointGesture);
                    break;
                case EditorTool.Rectangle:
                case EditorTool.Ellipse:
                case EditorTool.Cloud:
                    if (_dragged)
                    {
                        Gesture?.Invoke(this, RectGesture(press, local));
                    }

                    break;
                case EditorTool.Redact:
                    if (_dragged)
                    {
                        _redactions.Add(new PendingRedaction(press.PageIndex, RectGesture(press, local).PdfRect));
                        RedactionsChanged?.Invoke(this, EventArgs.Empty);
                    }
                    else if (_redactions.FindLastIndex(r => r.PageIndex == press.PageIndex && r.Rect.Contains(press.Pdf)) is var hit and >= 0)
                    {
                        // A click without dragging takes back the mark under it (the topmost, which is drawn last).
                        _redactions.RemoveAt(hit);
                        RedactionsChanged?.Invoke(this, EventArgs.Empty);
                        InvalidateVisual();
                    }

                    break;
                case EditorTool.Image:
                case EditorTool.Signature:
                case EditorTool.TextBox:
                case EditorTool.Stamp:
                case EditorTool.FormField:
                    Gesture?.Invoke(this, _dragged ? RectGesture(press, local) : pointGesture);
                    break;
                case EditorTool.Line:
                case EditorTool.Arrow:
                case EditorTool.Callout:
                    if (_dragged)
                    {
                        Gesture?.Invoke(this, new ToolGesture(_tool, press.PageIndex) { Start = press.Pdf, End = ToPdf(press.PageIndex, local) });
                    }

                    break;
            }

            _dragged = false;
            InvalidateVisual();
        }

        private ToolGesture RectGesture(PagePress press, Point local)
        {
            var info = _session!.Pages[press.PageIndex];
            var scale = _layout!.Scale;
            var pageBounds = new Rect(0, 0, info.DisplayWidth * scale, info.DisplayHeight * scale);
            var rect = new Rect(press.Local, local).Normalize().Intersect(pageBounds);
            if (rect.Width < 0 || rect.Height < 0)
            {
                rect = new Rect(press.Local, press.Local);
            }

            return new ToolGesture(_tool, press.PageIndex)
            {
                Start = press.Pdf,
                End = ToPdf(press.PageIndex, local),
                DisplayRect = new ViewRect(rect.X / scale, rect.Y / scale, rect.Width / scale, rect.Height / scale),
                PdfRect = PageTransform.ToPdf(info, new ViewRect(rect.X, rect.Y, rect.Width, rect.Height), scale),
            };
        }

        private void CancelGesture()
        {
            _press = null;
            _reshapeHandle = -1;
            _dragged = false;
            _ink = null;
            _inkLocal = null;
            InvalidateVisual();
        }

        private void UpdateCursor(Point? position)
        {
            Cursor = _tool switch
            {
                EditorTool.Hand => HandCursor,
                EditorTool.Highlight or EditorTool.Underline or EditorTool.StrikeOut or EditorTool.AddText => IBeamCursor,
                EditorTool.Select => SelectCursor(position),
                EditorTool.EditContent => ContentCursor(position),
                _ => CrossCursor,
            };
        }

        /// <summary>
        /// Picks what was pressed with the edit content tool: a handle of the selected item resizes or moves it, a
        /// double-click edits it, and anything else selects the item under the pointer, ready to drag.
        /// </summary>
        private void BeginContentPress(PagePress press)
        {
            ClearSelection();
            var handle = StampHandleAt(press.PageIndex, press.Local);
            if (handle < 0)
            {
                _selectedContent = ContentAt(press.PageIndex, press.Pdf);
                handle = _selectedContent is null ? -1 : MoveHandle;
                InvalidateVisual();
            }

            if (_selectedContent is { } content && press.ClickCount == 2)
            {
                _press = null;
                ContentActivated?.Invoke(this, content);
                return;
            }

            if (handle >= 0 && SelectedStampRect(press.PageIndex) is { } rect)
            {
                _reshapeHandle = handle;
                _reshapeStart = rect;
                _reshapeRect = rect;
                return;
            }

            _press = null;
        }

        private Cursor ContentCursor(Point? position)
        {
            if (position is not { } p || _session is null || !TryHitPage(p, 1, out var press))
            {
                return ArrowCursor;
            }

            var handle = StampHandleAt(press.PageIndex, press.Local);
            if (handle >= 0)
            {
                return handle == MoveHandle ? MoveCursor : CornerCursors[handle];
            }

            return ContentAt(press.PageIndex, press.Pdf) is null ? ArrowCursor : MoveCursor;
        }

        private Cursor SelectCursor(Point? position)
        {
            if (position is not { } p || _session is null || !TryHitPage(p, 1, out var press))
            {
                return ArrowCursor;
            }

            var handle = StampHandleAt(press.PageIndex, press.Local);
            if (handle >= 0)
            {
                return handle == MoveHandle ? MoveCursor : CornerCursors[handle];
            }

            if (_annotations.Any(a => a.PageIndex == press.PageIndex && a.Rect.Inflate(2).Contains(press.Pdf)))
            {
                return ArrowCursor;
            }

            if (HitLink(press.PageIndex, press.Pdf) is not null)
            {
                return HandCursor;
            }

            if (_session.TryGetText(press.PageIndex, out var text)
                && text.Chars.Any(c => c.HasBox && c.Box.Inflate(1).Contains(press.Pdf)))
            {
                return IBeamCursor;
            }

            return ArrowCursor;
        }
    }
}
