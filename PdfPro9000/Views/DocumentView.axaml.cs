using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PdfPro9000.Dialogs;
using PdfPro9000.Documents;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Ocr;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Security;
using PdfPro9000.Platform.Storage;
using PdfPro9000.Platform.Structure;
using PdfPro9000.Services;
using PdfPro9000.Services.Printing;
using PdfRenderOptions = PdfPro9000.Platform.Pdfium.RenderOptions;

namespace PdfPro9000.Views
{
    /// <summary>
    /// One open document in a tab: navigation pane (page thumbnails, bookmarks, comments) beside the page viewer.
    /// Carries out the document commands the main window's menus and toolbar call.
    /// </summary>
    public partial class DocumentView : UserControl
    {
        private const double ListThumbnailWidth = 120;
        private const double GridThumbnailWidth = 170;
        private const double DefaultNavWidth = 250;
        private const double DragDistance = 4;

        private static readonly DataFormat<int[]> PageDragFormat = DataFormat.CreateInProcessFormat<int[]>("PdfPro9000.Pages");
        private static readonly FuncTemplate<Panel?> ListPanel = new(() => new VirtualizingStackPanel());
        private static readonly FuncTemplate<Panel?> GridPanel = new(() => new WrapPanel());

        private readonly AppServices _services;
        private readonly ObservableCollection<ThumbnailItem> _thumbnails = new();
        private IReadOnlyList<OutlineItem> _outline = Array.Empty<OutlineItem>();
        private bool _selectingBookmark;

        private const double DefaultTextBoxWidth = 180;
        private const double DefaultTextBoxHeight = 50;

        private static readonly IReadOnlyList<(MarkupColor Value, string Text)> StyleColors = new[]
        {
            (MarkupColor.Red, "Red"),
            (MarkupColor.Blue, "Blue"),
            (new MarkupColor(46, 125, 50), "Green"),
            (new MarkupColor(239, 108, 0), "Orange"),
            (MarkupColor.Yellow, "Yellow"),
            (new MarkupColor(142, 36, 170), "Purple"),
            (MarkupColor.Black, "Black"),
        };
        private IReadOnlyList<AnnotationInfo> _annotations = Array.Empty<AnnotationInfo>();
        private List<SearchHit> _hits = new();
        private int _hitIndex = -1;
        private string _searchQuery = string.Empty;
        private SearchOptions _searchOptions = new();
        private int _searchVersion = -1;
        private int _searchSerial;
        private bool _organizing;
        private bool _syncingSelection;
        private bool _syncingScroll;
        private int _pendingPage = -1;
        private PointerPressedEventArgs? _dragPress;
        private Point _dragStart;
        private ThumbnailItem? _pressedSelected;
        private double _navWidth = DefaultNavWidth;
        private ScrollViewer? _thumbnailScroller;
        private List<ThumbnailItem> _thumbnailQueue = new();
        private bool _thumbnailUpdateQueued;
        private bool _thumbnailPumpRunning;

        /// <summary>Creates the view for an open document and wires up its viewer and navigation pane.</summary>
        public DocumentView(AppServices services, PdfDocumentSession session)
        {
            InitializeComponent();
            _services = services;
            Session = session;
            Thumbnails.ItemsSource = _thumbnails;
            Thumbnails.ItemsPanel = ListPanel;
            Viewer.Attach(session);
            Viewer.Gesture += OnGesture;
            Viewer.LinkActivated += OnLinkActivated;
            Viewer.CurrentPageChanged += async (_, _) =>
            {
                SyncThumbnailSelection();
                StatusChanged?.Invoke(this, EventArgs.Empty);
                await RefreshContentItemsAsync();
            };
            Viewer.ToolChanged += async (_, _) => await RefreshContentItemsAsync();
            Viewer.ContentActivated += async (_, item) => await EditContentAsync(item);
            Viewer.ContentReshaped += async (_, change) => await RunAsync("move it", () => Session.ModifyAsync(
                () => new PdfContentEditor(Session.Document).MoveAsync(change.Item, change.Rect),
                DocumentChange.Content));
            Viewer.ContentDeleteRequested += async (_, item) => await RunAsync("delete it", () => Session.ModifyAsync(
                () => new PdfContentEditor(Session.Document).DeleteAsync(item),
                DocumentChange.Content));
            Viewer.ZoomChanged += (_, _) => StatusChanged?.Invoke(this, EventArgs.Empty);
            Viewer.ScrollChanged += (_, _) => SyncScrollBars();
            Viewer.AnnotationSelected += (_, _) => SyncCommentSelection();
            Viewer.AnnotationActivated += async (_, annotation) => await EditCommentAsync(annotation);
            Viewer.DeleteRequested += async (_, _) => await DeleteCommentAsync(Viewer.SelectedAnnotation);
            Viewer.StampReshaped += async (_, change) => await RunAsync("resize the signature", () => Session.ModifyAsync(
                () => new PdfAnnotationEditor(Session.Document, _services.Clock).ReshapeStampAsync(change.Annotation.PageIndex, change.Annotation.AnnotationIndex, change.Rect),
                DocumentChange.Content));
            Viewer.RedactionsChanged += (_, _) => StatusChanged?.Invoke(this, EventArgs.Empty);
            Viewer.OperationFailed += (_, ex) => ShowError("fill in the form", ex);
            Viewer.SizeChanged += OnViewerSized;
            VerticalBar.ValueChanged += (_, e) => OnScrollBar(e.NewValue, vertical: true);
            HorizontalBar.ValueChanged += (_, e) => OnScrollBar(e.NewValue, vertical: false);
            session.Changed += OnDocumentChanged;
            session.StateChanged += (_, _) => StatusChanged?.Invoke(this, EventArgs.Empty);

            Thumbnails.SelectionChanged += OnThumbnailSelectionChanged;
            Thumbnails.DoubleTapped += OnThumbnailOpen;
            Thumbnails.KeyDown += OnThumbnailKey;
            Thumbnails.AddHandler(PointerPressedEvent, OnThumbnailPress, RoutingStrategies.Tunnel);
            Thumbnails.AddHandler(PointerMovedEvent, OnThumbnailDrag, RoutingStrategies.Tunnel);
            Thumbnails.AddHandler(PointerReleasedEvent, OnThumbnailRelease, RoutingStrategies.Tunnel);
            DragDrop.SetAllowDrop(Thumbnails, true);
            Thumbnails.AddHandler(DragDrop.DragOverEvent, OnThumbnailDragOver);
            Thumbnails.AddHandler(DragDrop.DropEvent, OnThumbnailDrop);
            Thumbnails.SizeChanged += (_, _) => QueueThumbnailUpdate();
            Thumbnails.Loaded += OnThumbnailsLoaded;
            NavTabs.SelectionChanged += (_, e) =>
            {
                if (ReferenceEquals(e.Source, NavTabs))
                {
                    QueueThumbnailUpdate();
                }
            };
            Bookmarks.SelectionChanged += OnBookmarkSelected;
            // Tunnel, so Alt+arrow reaches the bookmark commands before the tree items use arrows to move and expand.
            Bookmarks.AddHandler(KeyDownEvent, OnBookmarkKeyDown, RoutingStrategies.Tunnel);
            Comments.SelectionChanged += OnCommentSelected;
            Comments.DoubleTapped += async (_, _) => await EditSelectedCommentAsync();
            Comments.KeyDown += OnCommentKey;

            ApplySettings(services.Settings);
            BuildThumbnails();
            Loaded += async (_, _) => await LoadNavigationAsync();
        }

        /// <summary>Raised when the page, zoom, title or anything shown in the main window's status changes.</summary>
        public event EventHandler? StatusChanged;

        /// <summary>Raised with a short progress or result message for the status bar.</summary>
        public event EventHandler<string>? Message;

        /// <summary>Raised when a command made a new document to open in its own tab (extracted pages).</summary>
        public event EventHandler<SourcePdf>? OpenDocumentRequested;

        /// <summary>Raised to open a document made here (such as a comparison) under its own name.</summary>
        public event EventHandler<NamedPdf>? OpenNamedDocumentRequested;

        /// <summary>Raised after a one-shot tool (image, signature) was used, so the toolbar returns to Select.</summary>
        public event EventHandler? ToolFinished;

        /// <summary>The open document this view shows and edits.</summary>
        public PdfDocumentSession Session { get; }

        /// <summary>The page viewer, for zoom, page navigation and the current tool.</summary>
        public PdfViewer PageViewer => Viewer;

        /// <summary>True while the view shows the full-size thumbnail grid for organizing pages.</summary>
        public bool IsOrganizing => _organizing;

        /// <summary>Number of results from the last search.</summary>
        public int SearchHitCount => _hits.Count;

        /// <summary>One-based number of the current search result, or 0 when there is none.</summary>
        public int SearchHitNumber => _hitIndex + 1;

        private Window? Owner => TopLevel.GetTopLevel(this) as Window;

        /// <summary>Applies the user's settings: tool colors, page layout, render limit and navigation pane.</summary>
        public void ApplySettings(AppSettings settings)
        {
            Viewer.InkColor = ParseColor(settings.InkColor, MarkupColor.Blue);
            Viewer.InkWidth = settings.InkWidth;
            Viewer.ShapeColor = ParseColor(settings.ShapeColor, MarkupColor.Red);
            Viewer.MaxRenderPixels = Math.Clamp(_services.Configuration.MaxRenderPixels, 1024, 16384);
            Viewer.ViewMode = settings.PageViewMode;
            ShowNavigation(settings.ShowNavigationPane);
        }

        /// <summary>Uses the user's default zoom; call once when the document is first shown.</summary>
        public void ApplyDefaultZoom(ZoomMode mode)
        {
            if (mode == ZoomMode.Custom)
            {
                Viewer.SetZoom(1.0);
            }
            else
            {
                Viewer.SetZoomMode(mode);
            }
        }

        /// <summary>
        /// Shows or hides the navigation pane (thumbnails, bookmarks, comments), keeping its width for when it comes
        /// back. Ignored while organizing pages, which uses the pane for the page grid.
        /// </summary>
        public void ShowNavigation(bool show)
        {
            if (_organizing)
            {
                return;
            }

            var column = Root.ColumnDefinitions[0];
            if (show)
            {
                column.Width = new GridLength(_navWidth > 0 ? _navWidth : DefaultNavWidth);
                NavTabs.IsVisible = true;
                Splitter.IsVisible = true;
                QueueThumbnailUpdate();
            }
            else
            {
                if (column.Width.Value > 0)
                {
                    _navWidth = column.Width.Value;
                }

                column.Width = new GridLength(0);
                NavTabs.IsVisible = false;
                Splitter.IsVisible = false;
            }
        }

        /// <summary>Goes to a page now, or once the viewer has been laid out if it hasn't yet.</summary>
        public void GoToPage(int pageIndex)
        {
            if (Viewer.Bounds.Height > 0)
            {
                Viewer.GoToPage(pageIndex);
            }
            else
            {
                _pendingPage = pageIndex;
            }
        }

        /// <summary>Switches between the page view and a full-size grid of page thumbnails for organizing.</summary>
        public void SetOrganizing(bool organizing)
        {
            if (_organizing == organizing)
            {
                return;
            }

            var navColumn = Root.ColumnDefinitions[0];
            var viewerColumn = Root.ColumnDefinitions[2];
            if (organizing)
            {
                if (navColumn.Width.Value > 0)
                {
                    _navWidth = navColumn.Width.Value;
                }

                _organizing = true;
                NavTabs.SelectedIndex = 0;
                NavTabs.IsVisible = true;
                navColumn.Width = new GridLength(1, GridUnitType.Star);
                Splitter.IsVisible = false;
                ViewerHost.IsVisible = false;
                viewerColumn.Width = new GridLength(0);
                Thumbnails.ItemsPanel = GridPanel;
            }
            else
            {
                _organizing = false;
                viewerColumn.Width = new GridLength(1, GridUnitType.Star);
                ViewerHost.IsVisible = true;
                Thumbnails.ItemsPanel = ListPanel;
                navColumn.Width = new GridLength(_navWidth);
                ShowNavigation(_services.Settings.ShowNavigationPane);
            }

            BuildThumbnails();
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Undoes the last change, after any typing in a form field has reached the document.</summary>
        public async Task UndoAsync()
        {
            await Viewer.FlushFormAsync();
            await RunAsync("undo", Session.UndoAsync);
        }

        /// <summary>Redoes the last undone change, after any typing in a form field has reached the document.</summary>
        public async Task RedoAsync()
        {
            await Viewer.FlushFormAsync();
            await RunAsync("redo", Session.RedoAsync);
        }

        /// <summary>Saves to a file; returns false if it failed (the error has been shown).</summary>
        public async Task<bool> SaveToAsync(string path)
        {
            await Viewer.FlushFormAsync();
            var saved = false;
            await RunAsync("save the file", async () =>
            {
                await Session.SaveAsync(path);
                saved = true;
            });
            return saved;
        }

        /// <summary>Copies the selected text to the clipboard; does nothing when no text is selected.</summary>
        public async Task CopyAsync()
        {
            var text = await Viewer.GetSelectedTextAsync();
            if (!string.IsNullOrEmpty(text) && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(text);
                Message?.Invoke(this, "Copied.");
            }
        }

        /// <summary>Selects all the text on the current page.</summary>
        public Task SelectAllAsync() => Viewer.SelectAllAsync();

        /// <summary>Asks what to print and sends it to the printer, including anything just typed into form fields.</summary>
        public Task PrintAsync() => RunAsync("print", async () =>
        {
            await Viewer.FlushFormAsync();
            if (Owner is { } owner && await PrintService.PrintAsync(Session, Viewer.CurrentPage, owner))
            {
                Message?.Invoke(this, "Sent to the printer.");
            }
        });

        /// <summary>
        /// Finds text across the document. A new query (or options, or an edited document) searches every page;
        /// the same query again moves to the next or previous result, wrapping around.
        /// </summary>
        public async Task FindAsync(string query, SearchOptions options, bool forward)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                ClearSearch();
                return;
            }

            if (query != _searchQuery || options != _searchOptions || Session.Version != _searchVersion)
            {
                var serial = ++_searchSerial;
                var version = Session.Version;
                var hits = new List<SearchHit>();
                for (var page = 0; page < Session.Pages.Count; page++)
                {
                    var text = await Session.GetTextAsync(page);
                    if (serial != _searchSerial || version != Session.Version)
                    {
                        return;
                    }

                    hits.AddRange(TextSearcher.Find(text, query, options));
                }

                _hits = hits;
                _searchQuery = query;
                _searchOptions = options;
                _searchVersion = version;
                var current = Viewer.CurrentPage;
                _hitIndex = hits.FindIndex(h => h.Range.PageIndex >= current);
                if (_hitIndex < 0 && hits.Count > 0)
                {
                    _hitIndex = 0;
                }
            }
            else if (_hits.Count > 0)
            {
                _hitIndex = ((_hitIndex + (forward ? 1 : -1)) % _hits.Count + _hits.Count) % _hits.Count;
            }

            Viewer.ShowSearchHits(_hits, _hitIndex);
            if (_hitIndex >= 0)
            {
                var hit = _hits[_hitIndex];
                Viewer.ScrollIntoView(hit.Range.PageIndex, hit.Rects.Count > 0 ? hit.Rects[0] : default);
            }

            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Removes the search highlights and stops any search still running.</summary>
        public void ClearSearch()
        {
            _searchSerial++;
            _hits = new List<SearchHit>();
            _hitIndex = -1;
            _searchQuery = string.Empty;
            Viewer.ShowSearchHits(_hits, -1);
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Rotates the target pages: the selected thumbnails, or else the current page.</summary>
        /// <param name="quarterTurns">Quarter turns to rotate by: positive is clockwise, negative counterclockwise.</param>
        public Task RotateAsync(int quarterTurns) => RunAsync("rotate the pages", () =>
            Session.ModifyAsync(() => new PdfPageEditor(Session.Document).RotateAsync(TargetPages(), quarterTurns), DocumentChange.Structure));

        /// <summary>Deletes pages, refusing to delete them all since a PDF needs at least one page.</summary>
        /// <param name="pages">Zero-based page indexes, or null to ask, suggesting the target pages.</param>
        public async Task DeletePagesAsync(IReadOnlyList<int>? pages = null)
        {
            pages ??= await FormDialog.AskPagesAsync(Owner, "Delete pages", Session.Pages.Count, PageRangeParser.Format(TargetPages()), "Delete");
            if (pages is null || pages.Count == 0)
            {
                return;
            }

            if (pages.Count >= Session.Pages.Count)
            {
                await MessageDialog.ShowAsync(Owner, "A PDF needs at least one page, so not every page can be deleted.", "Delete pages");
                return;
            }

            await RunAsync("delete the pages", () =>
                Session.ModifyAsync(() => new PdfPageEditor(Session.Document).DeleteAsync(pages), DocumentChange.Structure));
        }

        /// <summary>Copies pages into a new document that opens in its own tab; this document doesn't change.</summary>
        /// <param name="pages">Zero-based page indexes, or null to ask, suggesting the target pages.</param>
        public async Task ExtractPagesAsync(IReadOnlyList<int>? pages = null)
        {
            pages ??= await FormDialog.AskPagesAsync(Owner, "Extract pages", Session.Pages.Count, PageRangeParser.Format(TargetPages()), "Extract");
            if (pages is null || pages.Count == 0)
            {
                return;
            }

            await RunAsync("extract the pages", async () =>
            {
                var bytes = await new PdfPageEditor(Session.Document).ExtractAsync(pages);
                OpenDocumentRequested?.Invoke(this, new SourcePdf(bytes, null));
            });
        }

        /// <summary>Inserts a blank page, the size of the current page, after the target pages.</summary>
        public Task InsertBlankPageAsync() => RunAsync("insert a page", () =>
        {
            var reference = Session.Pages[Math.Clamp(Viewer.CurrentPage, 0, Session.Pages.Count - 1)];
            var index = TargetPages().Max() + 1;
            return Session.ModifyAsync(() => new PdfPageEditor(Session.Document).InsertBlankAsync(index, reference.Width, reference.Height), DocumentChange.Structure);
        });

        /// <summary>Inserts the pages of chosen PDFs or images after the target pages.</summary>
        public async Task InsertFromFileAsync()
        {
            if (Owner is not { } owner)
            {
                return;
            }

            var files = await FileDialogs.OpenFilesAsync(owner, "Insert pages from", true, FileTypes.PdfAndImages, FileTypes.Pdf, FileTypes.Images);
            if (files.Count > 0)
            {
                await InsertFilesAsync(files, TargetPages().Max() + 1);
            }
        }

        /// <summary>
        /// Saves the document as several files, every few pages or by page ranges, in a folder the person picks.
        /// The document itself doesn't change.
        /// </summary>
        public async Task SplitAsync()
        {
            var dialog = new FormDialog(Owner, "Split document", "Split");
            var mode = dialog.AddChoice("Split", new[] { (true, "Every few pages"), (false, "By page ranges") }, true);
            var every = dialog.AddNumber("Pages per file (for \"every few pages\")", 1, 1, Math.Max(1, Session.Pages.Count));
            var ranges = dialog.AddText("Page ranges, one file each (for \"by page ranges\")", "1-2, 3-4", hint: "Commas separate the files. For example 1-3, 4-9, 10-");
            dialog.Validate = () => !mode() && !SplitPlanner.TryByRanges(ranges.Text ?? string.Empty, Session.Pages.Count, out _, out var error) ? error : null;
            if (!await dialog.ShowAsync() || Owner is not { } owner)
            {
                return;
            }

            IReadOnlyList<IReadOnlyList<int>> groups;
            if (mode())
            {
                groups = SplitPlanner.EveryNPages(Session.Pages.Count, (int)every());
            }
            else
            {
                SplitPlanner.TryByRanges(ranges.Text ?? string.Empty, Session.Pages.Count, out groups, out _);
            }

            var folder = await FileDialogs.PickFolderAsync(owner, "Choose where to save the files", Session.FilePath is null ? null : Path.GetDirectoryName(Session.FilePath));
            if (folder is null)
            {
                return;
            }

            await RunAsync("split the document", async () =>
            {
                var editor = new PdfPageEditor(Session.Document);
                var source = Path.Combine(folder, Session.DisplayName);
                foreach (var group in groups)
                {
                    var path = OutputFileNamer.Unique(Path.Combine(folder, OutputFileNamer.ForPages(source, group)), File.Exists);
                    await File.WriteAllBytesAsync(path, await editor.ExtractAsync(group));
                }

                Message?.Invoke(this, $"Created {groups.Count} file{(groups.Count == 1 ? string.Empty : "s")} in {folder}.");
                await owner.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder));
            });
        }

        /// <summary>
        /// Adds a line of text, such as page numbers, at a corner or edge of the chosen pages. The text can include
        /// the page number, page count, date and file name.
        /// </summary>
        public async Task AddHeaderFooterAsync()
        {
            var dialog = new FormDialog(Owner, "Add header and footer", "Add");
            var text = dialog.AddText("Text", "Page {page} of {total}", hint: "{page} is the page number, {total} the number of pages, {date} today's date and {file} the file name.");
            var position = dialog.AddChoice("Position", new[]
            {
                (PagePosition.TopLeft, "Top left"), (PagePosition.TopCenter, "Top center"), (PagePosition.TopRight, "Top right"),
                (PagePosition.BottomLeft, "Bottom left"), (PagePosition.BottomCenter, "Bottom center"), (PagePosition.BottomRight, "Bottom right"),
            }, PagePosition.BottomCenter);
            var size = dialog.AddNumber("Font size (points)", 10, 4, 72);
            var margin = dialog.AddNumber("Distance from the edge (points)", 36, 0, 300);
            var start = dialog.AddNumber("First page number", 1, 0, 100000);
            var color = dialog.AddChoice("Color", TextColors(), MarkupColor.Black);
            var pages = dialog.AddPageRange("Pages", Session.Pages.Count);
            dialog.Validate = () => string.IsNullOrWhiteSpace(text.Text) ? "Enter the header or footer text." : null;
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var options = new HeaderFooterOptions(text.Text ?? string.Empty, position(), size(), margin(), color(), (int)start());
            await RunAsync("add the header and footer", () => Session.ModifyAsync(
                () => new PdfContentWriter(Session.Document).AddHeaderFooterAsync(options, pages(), Session.DisplayName, _services.Clock.Now),
                DocumentChange.Content));
        }

        /// <summary>Adds angled, see-through text such as CONFIDENTIAL across the chosen pages.</summary>
        public async Task AddWatermarkAsync()
        {
            var dialog = new FormDialog(Owner, "Add watermark", "Add");
            var text = dialog.AddText("Text", "CONFIDENTIAL");
            var size = dialog.AddNumber("Font size (points)", 72, 8, 400);
            var angle = dialog.AddNumber("Angle (degrees)", 45, -180, 180);
            var opacity = dialog.AddNumber("Opacity (percent)", 25, 5, 100);
            var color = dialog.AddChoice("Color", TextColors(), MarkupColor.Red);
            var pages = dialog.AddPageRange("Pages", Session.Pages.Count);
            dialog.Validate = () => string.IsNullOrWhiteSpace(text.Text) ? "Enter the watermark text." : null;
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var chosen = color();
            var options = new WatermarkOptions(text.Text ?? string.Empty, size(), angle(), chosen with { A = (byte)Math.Round(opacity() * 2.55) });
            await RunAsync("add the watermark", () => Session.ModifyAsync(
                () => new PdfContentWriter(Session.Document).AddWatermarkAsync(options, pages()),
                DocumentChange.Content));
        }

        /// <summary>Turns comments and form fields on the chosen pages into ordinary page content that can't be edited.</summary>
        public async Task FlattenAsync()
        {
            var pages = await FormDialog.AskPagesAsync(Owner, "Flatten comments and form fields", Session.Pages.Count, "all", "Flatten");
            if (pages is null)
            {
                return;
            }

            await RunAsync("flatten the pages", () => Session.ModifyAsync(() => new PdfPageEditor(Session.Document).FlattenAsync(pages), DocumentChange.Content));
        }

        /// <summary>
        /// Recognizes text in scanned pages with Tesseract and adds it as invisible, searchable text.
        /// Pages that already have text are skipped.
        /// </summary>
        public async Task RecognizeTextAsync()
        {
            if (!_services.Ocr.IsAvailable)
            {
                await MessageDialog.ShowAsync(Owner, "The text recognition data is missing. Reinstall PDF Pro 9000 to restore it.", "Recognize text");
                return;
            }

            var pages = await FormDialog.AskPagesAsync(Owner, "Recognize text (OCR)", Session.Pages.Count, "all", "Recognize");
            if (pages is null)
            {
                return;
            }

            await RunAsync("recognize text", async () =>
            {
                var results = new Dictionary<int, IReadOnlyList<OcrWord>>();
                var skipped = 0;
                for (var i = 0; i < pages.Count; i++)
                {
                    var index = pages[i];
                    Message?.Invoke(this, $"Recognizing text on page {index + 1} ({i + 1} of {pages.Count})...");
                    var existing = await Session.GetTextAsync(index);
                    if (existing.Text.Count(c => !char.IsWhiteSpace(c)) > 20)
                    {
                        skipped++;
                        continue;
                    }

                    var info = Session.Pages[index];
                    var ppp = Math.Min(300.0 / 72, OcrService.MaxImageDimension / Math.Max(info.DisplayWidth, info.DisplayHeight));
                    var (width, height) = PdfiumDocument.PixelSize(info, ppp);
                    var image = await Session.Document.RenderAsync(index, ppp, new PixelRegion(0, 0, width, height), new PdfRenderOptions(IncludeForms: false));
                    results[index] = await _services.Ocr.RecognizeAsync(image, ppp);
                }

                var found = results.Values.Sum(w => w.Count);
                if (found > 0)
                {
                    var writer = new PdfContentWriter(Session.Document);
                    await Session.ModifyAsync(
                        async () =>
                        {
                            foreach (var (index, words) in results)
                            {
                                if (words.Count > 0)
                                {
                                    await writer.AddInvisibleTextAsync(index, words);
                                }
                            }
                        },
                        DocumentChange.Content);
                }

                var skippedNote = skipped > 0 ? $" {skipped} page{(skipped == 1 ? " already has" : "s already have")} text and {(skipped == 1 ? "was" : "were")} skipped." : string.Empty;
                Message?.Invoke(this, $"Recognized {found} word{(found == 1 ? string.Empty : "s")}.{skippedNote}");
            });
        }

        /// <summary>
        /// After confirmation, permanently erases the content under the redaction marks across the whole file, as one
        /// undoable step. Pages whose content can't be removed safely otherwise are turned into images.
        /// </summary>
        public async Task ApplyRedactionsAsync()
        {
            var marks = Viewer.PendingRedactions.ToList();
            if (marks.Count == 0)
            {
                await MessageDialog.ShowAsync(Owner, "Mark areas first: choose Mark for redaction, then drag over what should be removed.", "Apply redactions");
                return;
            }

            var pageCount = marks.Select(m => m.PageIndex).Distinct().Count();
            var signedNote = Session.Document.IsSigned ? "\n\nThis document is signed. Redacting changes what was signed, so its signatures will no longer be valid." : string.Empty;
            var answer = await MessageDialog.ShowAsync(
                Owner,
                $"Permanently remove the {marks.Count} marked area{(marks.Count == 1 ? string.Empty : "s")} on {pageCount} page{(pageCount == 1 ? string.Empty : "s")}?\n\nThe marked content is erased from the file, not just covered, and comments over the marks are deleted. The rest of each page stays as it was.{signedNote}",
                "Apply redactions",
                MessageButtons.OkCancel,
                MessageKind.Warning);
            if (answer != MessageResult.Ok)
            {
                return;
            }

            await RunAsync("apply the redactions", async () =>
            {
                // Applied to a copy of the whole file, so nothing redacted survives in an earlier revision or in a form
                // field's value, and the change is one undo step.
                var byPage = marks.GroupBy(m => m.PageIndex).ToDictionary(g => g.Key, g => (IReadOnlyList<PdfRect>)g.Select(m => m.Rect).ToArray());
                var asImages = 0;
                await Session.ReplaceAsync(
                    async bytes =>
                    {
                        var result = await PdfRedactor.ApplyToFileAsync(bytes, Session.Password, byPage, _services.Configuration.RedactionDpi);
                        asImages = result.PagesAsImages;
                        return result.Bytes;
                    },
                    Session.Password);
                Viewer.ClearRedactions();
                Message?.Invoke(this, asImages == 0
                    ? "Redactions applied. Save the file to keep them."
                    : $"Redactions applied. {asImages} page{(asImages == 1 ? " was" : "s were")} turned into an image to remove content safely; run Recognize text to make {(asImages == 1 ? "it" : "them")} searchable again. Save the file to keep the redactions.");
            });
        }

        /// <summary>
        /// Marks every occurrence of the typed words and phrases, and of the chosen kinds of personal information, for
        /// redaction, so the person can review the marks before applying them.
        /// </summary>
        public async Task FindAndMarkRedactionsAsync()
        {
            var dialog = new FormDialog(Owner, "Find and mark for redaction", "Mark");
            var terms = dialog.AddText("Words or phrases", string.Empty, multiline: true, hint: "One per line.");
            var emails = dialog.AddCheck("Email addresses", false);
            var phones = dialog.AddCheck("Phone numbers", false);
            var ssns = dialog.AddCheck("Social Security numbers", false);
            var cards = dialog.AddCheck("Credit card numbers", false);
            var matchCase = dialog.AddCheck("Match case", false);
            var wholeWords = dialog.AddCheck("Whole words only", true);
            dialog.Validate = () =>
                string.IsNullOrWhiteSpace(terms.Text) && emails.IsChecked != true && phones.IsChecked != true && ssns.IsChecked != true && cards.IsChecked != true
                    ? "Type something to find or choose a kind of information."
                    : null;
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var patterns = (emails.IsChecked == true ? RedactionPattern.EmailAddresses : RedactionPattern.None)
                | (phones.IsChecked == true ? RedactionPattern.PhoneNumbers : RedactionPattern.None)
                | (ssns.IsChecked == true ? RedactionPattern.SocialSecurityNumbers : RedactionPattern.None)
                | (cards.IsChecked == true ? RedactionPattern.CardNumbers : RedactionPattern.None);
            var words = (terms.Text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var options = new SearchOptions(matchCase.IsChecked == true, wholeWords.IsChecked == true);
            await RunAsync("find text to redact", async () =>
            {
                var marks = new List<PendingRedaction>();
                for (var page = 0; page < Session.Pages.Count; page++)
                {
                    var text = await Session.GetTextAsync(page);
                    marks.AddRange(RedactionFinder.Find(text, words, patterns, options)
                        .SelectMany(hit => hit.Rects)
                        .Select(rect => new PendingRedaction(page, rect.Inflate(1))));
                }

                if (marks.Count == 0)
                {
                    Message?.Invoke(this, "Nothing matching was found. Scanned pages need Recognize text before they can be searched.");
                    return;
                }

                Viewer.AddRedactions(marks);
                var pages = marks.Select(mark => mark.PageIndex).Distinct().Count();
                Message?.Invoke(this, $"Marked {marks.Count} place{(marks.Count == 1 ? string.Empty : "s")} on {pages} page{(pages == 1 ? string.Empty : "s")}. Check them, then choose Apply redactions.");
            });
        }

        /// <summary>Removes information the reader doesn't see but the file carries, as one undoable step.</summary>
        public async Task RemoveHiddenInformationAsync()
        {
            var dialog = new FormDialog(Owner, "Remove hidden information", "Remove");
            dialog.AddNote("Choose what to take out of the file. Undo brings it back until you close the document.");
            var metadata = dialog.AddCheck("Document properties and metadata (author, title, dates)", true);
            var scripts = dialog.AddCheck("Scripts and automatic actions", true);
            var attachments = dialog.AddCheck("Attached files", true);
            var comments = dialog.AddCheck("Comments and markup (form fields and links stay)", false);
            var privateData = dialog.AddCheck("Data other programs saved for themselves", true);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var options = new SanitizeOptions(metadata.IsChecked == true, scripts.IsChecked == true, attachments.IsChecked == true, comments.IsChecked == true, privateData.IsChecked == true);
            await Viewer.FlushFormAsync();
            if (!await ConfirmRewriteAsync("Remove hidden information"))
            {
                return;
            }

            await RunAsync("remove hidden information", async () =>
            {
                IReadOnlyList<string> removed = Array.Empty<string>();
                await Session.ReplaceAsync(
                    async bytes =>
                    {
                        (var cleaned, removed) = await PdfSanitizer.SanitizeAsync(bytes, Session.Password, options);
                        return cleaned;
                    },
                    Session.Password);
                Message?.Invoke(this, removed.Count == 0
                    ? "There was nothing of those kinds to remove."
                    : $"Removed {string.Join(", ", removed)}. Save the file to keep the changes.");
            });
        }

        /// <summary>
        /// Encrypts the document with a password to open it, an optional permissions password, and the chosen
        /// printing, copying and editing permissions, as one undoable step.
        /// </summary>
        public async Task ProtectAsync()
        {
            var dialog = new FormDialog(Owner, "Protect with password", "Protect");
            dialog.AddNote("Anyone opening this PDF will need the password. Keep it somewhere safe: it can't be recovered.");
            var open = dialog.AddPassword("Password to open");
            var confirm = dialog.AddPassword("Type it again");
            var permissions = dialog.AddPassword("Password to change permissions (optional)");
            var print = dialog.AddCheck("Allow printing", true);
            var copy = dialog.AddCheck("Allow copying text and images", true);
            var edit = dialog.AddCheck("Allow editing", true);
            dialog.Validate = () => string.IsNullOrEmpty(open.Text)
                ? "Enter a password."
                : open.Text != confirm.Text
                    ? "The passwords don't match."
                    : string.IsNullOrEmpty(permissions.Text) && (print.IsChecked != true || copy.IsChecked != true || edit.IsChecked != true)
                        ? "To limit printing, copying or editing, also enter a password to change permissions. Without one, anyone who can open the file could lift the limits."
                        : permissions.Text == open.Text && (print.IsChecked != true || copy.IsChecked != true || edit.IsChecked != true)
                            ? "The password to change permissions must be different from the password to open, or anyone who can open the file could lift the limits."
                            : null;
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var options = new ProtectionOptions(open.Text ?? string.Empty, permissions.Text ?? string.Empty, print.IsChecked == true, copy.IsChecked == true, edit.IsChecked == true);
            var current = Session.Password;
            await Viewer.FlushFormAsync();
            if (!await ConfirmRewriteAsync("Protect with password"))
            {
                return;
            }

            await RunAsync("protect the document", async () =>
            {
                await Session.ReplaceAsync(bytes => _services.Security.ProtectAsync(bytes, options, current), options.OpenPassword);
                Message?.Invoke(this, "Protected. Save the file to keep the password.");
            });
        }

        /// <summary>Removes the password and permission restrictions, as one undoable step.</summary>
        public async Task RemoveSecurityAsync()
        {
            if (!Session.Document.IsEncrypted)
            {
                await MessageDialog.ShowAsync(Owner, "This document isn't password protected.", "Remove password");
                return;
            }

            await Viewer.FlushFormAsync();
            if (!await ConfirmRewriteAsync("Remove password"))
            {
                return;
            }

            await RunAsync("remove the password", async () =>
            {
                await Session.ReplaceAsync(_ => Session.Document.SaveAsync(removeSecurity: true), null);
                Message?.Invoke(this, "Password removed. Save the file to keep the change.");
            });
        }

        /// <summary>
        /// Shows the file and document details and lets the person edit the title, author, subject and keywords,
        /// which are written as one undoable step.
        /// </summary>
        public async Task ShowPropertiesAsync()
        {
            DocumentProperties properties;
            try
            {
                properties = await new PdfNavigationReader(Session.Document).GetPropertiesAsync();
            }
            catch (PdfOperationException ex)
            {
                ShowError("read the properties", ex);
                return;
            }

            var dialog = new FormDialog(Owner, "Document properties", "Save changes");
            var size = Session.FilePath is not null && File.Exists(Session.FilePath) ? FileSizeFormatter.Format(new FileInfo(Session.FilePath).Length) : "not saved yet";
            dialog.AddNote(string.Join(
                Environment.NewLine,
                $"File: {Session.FilePath ?? Session.DisplayName}",
                $"Size: {size}",
                $"Pages: {properties.PageCount}    PDF version: {properties.Version}",
                $"Created: {FormatDate(properties.Created)}    Modified: {FormatDate(properties.Modified)}",
                $"Application: {properties.Creator}    PDF producer: {properties.Producer}",
                $"Password protected: {(properties.IsEncrypted ? "yes" : "no")}    Form fields: {(properties.HasForm ? "yes" : "no")}"));
            var title = dialog.AddText("Title", properties.Title);
            var author = dialog.AddText("Author", properties.Author);
            var subject = dialog.AddText("Subject", properties.Subject);
            var keywords = dialog.AddText("Keywords", properties.Keywords);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var update = new MetadataUpdate(title.Text ?? string.Empty, author.Text ?? string.Empty, subject.Text ?? string.Empty, keywords.Text ?? string.Empty);
            if (update == new MetadataUpdate(properties.Title, properties.Author, properties.Subject, properties.Keywords))
            {
                return;
            }

            var password = Session.Password;
            await Viewer.FlushFormAsync();
            if (!await ConfirmRewriteAsync("Document properties"))
            {
                return;
            }

            await RunAsync("update the properties", () => Session.ReplaceAsync(bytes => _services.Security.SetMetadataAsync(bytes, update, password), password));
        }

        /// <summary>Saves the chosen pages as PNG or JPEG images, one file per page, in a folder the person picks.</summary>
        public async Task ExportImagesAsync()
        {
            var dialog = new FormDialog(Owner, "Export pages as images", "Export");
            var format = dialog.AddChoice("Format", new[] { (".png", "PNG (sharp text, larger files)"), (".jpg", "JPEG (photos, smaller files)") }, ".png");
            var dpi = dialog.AddNumber("Resolution (dots per inch)", 150, 36, 600);
            var pages = dialog.AddPageRange("Pages", Session.Pages.Count);
            if (!await dialog.ShowAsync() || Owner is not { } owner)
            {
                return;
            }

            var folder = await FileDialogs.PickFolderAsync(owner, "Choose where to save the images", Session.FilePath is null ? null : Path.GetDirectoryName(Session.FilePath));
            if (folder is null)
            {
                return;
            }

            await RunAsync("export the images", async () =>
            {
                var chosen = pages();
                var resolution = dpi();
                foreach (var index in chosen)
                {
                    Message?.Invoke(this, $"Exporting page {index + 1}...");
                    var info = Session.Pages[index];
                    var ppp = resolution / 72;
                    var (width, height) = PdfiumDocument.PixelSize(info, ppp);
                    var image = await Session.Document.RenderAsync(index, ppp, new PixelRegion(0, 0, width, height), new PdfRenderOptions());
                    var path = OutputFileNamer.Unique(Path.Combine(folder, OutputFileNamer.ForPageImage(Session.DisplayName, index, Session.Pages.Count, format())), File.Exists);
                    BitmapConversion.Save(image, resolution, path);
                }

                Message?.Invoke(this, $"Exported {chosen.Count} image{(chosen.Count == 1 ? string.Empty : "s")} to {folder}.");
            });
        }

        /// <summary>Saves the text of every page to a plain text file the person picks.</summary>
        public async Task ExportTextAsync()
        {
            if (Owner is not { } owner)
            {
                return;
            }

            var path = await FileDialogs.SaveFileAsync(owner, "Export text", Path.ChangeExtension(Session.DisplayName, ".txt"), "txt", Session.FilePath is null ? null : Path.GetDirectoryName(Session.FilePath), FileTypes.Text);
            if (path is null)
            {
                return;
            }

            await RunAsync("export the text", async () =>
            {
                var text = await new PdfTextReader(Session.Document).GetAllTextAsync();
                await File.WriteAllTextAsync(path, text);
                Message?.Invoke(this, "Text exported.");
            });
        }

        /// <summary>
        /// Runs a command, showing any failure to the person instead of crashing. This is the UI boundary for
        /// document commands, so it catches everything the engine, file system or PDF libraries can throw.
        /// </summary>
        public async Task RunAsync(string action, Func<Task> work)
        {
            try
            {
                await work();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                ShowError(action, ex);
            }
        }

        private static string FormatDate(DateTimeOffset? date) => date?.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) ?? "unknown";

        private static MarkupColor ParseColor(string text, MarkupColor fallback) => MarkupColor.TryParse(text, out var color) ? color : fallback;

        private static IReadOnlyList<(MarkupColor Value, string Text)> TextColors() => new[]
        {
            (MarkupColor.Black, "Black"),
            (new MarkupColor(110, 110, 110), "Gray"),
            (MarkupColor.Red, "Red"),
            (MarkupColor.Blue, "Blue"),
            (new MarkupColor(46, 125, 50), "Green"),
        };

        private static ThumbnailItem? ItemFrom(object? source) =>
            (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as ThumbnailItem;

        private void ShowError(string action, Exception ex)
        {
            Message?.Invoke(this, string.Empty);
            _ = MessageDialog.ShowAsync(Owner, $"Couldn't {action}.\n\n{ex.Message}", "PDF Pro 9000", MessageButtons.Ok, MessageKind.Warning);
        }

        private IReadOnlyList<int> SelectedPages() =>
            (Thumbnails.SelectedItems?.Cast<ThumbnailItem>() ?? Enumerable.Empty<ThumbnailItem>()).Select(t => t.Index).OrderBy(i => i).ToArray();

        /// <summary>The pages a page command applies to: the selected thumbnails, or else the current page.</summary>
        private IReadOnlyList<int> TargetPages()
        {
            var selected = SelectedPages();
            if (selected.Count > 0 && (_organizing || Thumbnails.IsKeyboardFocusWithin || selected.Count > 1))
            {
                return selected;
            }

            return new[] { Math.Clamp(Viewer.CurrentPage, 0, Math.Max(0, Session.Pages.Count - 1)) };
        }

        private void OnViewerSized(object? sender, SizeChangedEventArgs e)
        {
            if (_pendingPage >= 0 && e.NewSize.Height > 0)
            {
                var page = _pendingPage;
                _pendingPage = -1;
                Dispatcher.UIThread.Post(() => Viewer.GoToPage(page), DispatcherPriority.Loaded);
            }
        }

        /// <summary>Shows the viewer's scroll position on the scroll bars.</summary>
        private void SyncScrollBars()
        {
            _syncingScroll = true;
            try
            {
                VerticalBar.Maximum = Math.Max(0, Viewer.ExtentHeight - Viewer.ViewportHeight);
                VerticalBar.ViewportSize = Viewer.ViewportHeight;
                VerticalBar.LargeChange = Viewer.ViewportHeight * 0.9;
                VerticalBar.SmallChange = 48;
                VerticalBar.Value = Viewer.VerticalOffset;

                var horizontalRoom = Viewer.ExtentWidth - Viewer.ViewportWidth;
                HorizontalBar.IsVisible = horizontalRoom > 0.5;
                HorizontalBar.Maximum = Math.Max(0, horizontalRoom);
                HorizontalBar.ViewportSize = Viewer.ViewportWidth;
                HorizontalBar.LargeChange = Viewer.ViewportWidth * 0.9;
                HorizontalBar.SmallChange = 48;
                HorizontalBar.Value = Viewer.HorizontalOffset;
            }
            finally
            {
                _syncingScroll = false;
            }
        }

        private void OnScrollBar(double value, bool vertical)
        {
            if (_syncingScroll)
            {
                return;
            }

            if (vertical)
            {
                Viewer.SetVerticalOffset(value);
            }
            else
            {
                Viewer.SetHorizontalOffset(value);
            }
        }

        private int _contentVersion;

        /// <summary>
        /// Reads the editable text lines and images of the current page and its neighbors for the edit content tool.
        /// Only the latest request is shown, as pages change quickly while scrolling.
        /// </summary>
        private async Task RefreshContentItemsAsync()
        {
            if (Viewer.Tool != EditorTool.EditContent)
            {
                return;
            }

            var version = ++_contentVersion;
            var current = Viewer.CurrentPage;
            var editor = new PdfContentEditor(Session.Document);
            var items = new List<ContentItem>();
            try
            {
                // The document's own count, not the view's: during a page delete the view may still list the old pages.
                for (var page = Math.Max(0, current - 1); page <= Math.Min(Session.Document.PageCount - 1, current + 1); page++)
                {
                    items.AddRange(await editor.GetItemsAsync(page));
                }
            }
            catch (Exception ex) when (ex is PdfOperationException or ArgumentOutOfRangeException or ObjectDisposedException)
            {
                // A page that can't be read, or is gone because the pages changed or the tab closed, has nothing to
                // edit; the next change refreshes the list again.
                items.Clear();
            }

            if (version == _contentVersion && Viewer.Tool == EditorTool.EditContent)
            {
                Viewer.SetContentItems(items);
            }
        }

        /// <summary>Changes a line of text (in a dialog) or puts another picture in an image's place.</summary>
        private async Task EditContentAsync(ContentItem item)
        {
            var editor = new PdfContentEditor(Session.Document);
            if (item.Kind == ContentItemKind.Text)
            {
                var text = await FormDialog.AskTextAsync(Owner, "Edit text", "Text", item.Text, allowEmpty: true);
                if (text is null || text == item.Text)
                {
                    return;
                }

                bool? kept = null;
                await RunAsync("change the text", () => Session.ModifyAsync(async () => kept = await editor.ReplaceTextAsync(item, text), DocumentChange.Content));
                if (kept == false)
                {
                    Message?.Invoke(this, "The line's own font doesn't have all of these letters, so the line now uses a similar standard font.");
                }

                return;
            }

            if (Owner is not { } owner)
            {
                return;
            }

            var files = await FileDialogs.OpenFilesAsync(owner, "Choose a picture", false, FileTypes.Images, FileTypes.All);
            if (files.Count == 0)
            {
                return;
            }

            await RunAsync("replace the image", async () =>
            {
                var image = BitmapConversion.LoadImageFile(files[0])[0];
                await Session.ModifyAsync(() => editor.ReplaceImageAsync(item, image), DocumentChange.Content);
            });
        }

        private async void OnDocumentChanged(object? sender, DocumentChange change)
        {
            if (change == DocumentChange.Structure || _thumbnails.Count != Session.Pages.Count)
            {
                BuildThumbnails();
            }
            else
            {
                foreach (var item in _thumbnails)
                {
                    item.Invalidate();
                }

                QueueThumbnailUpdate();
            }

            await RefreshAnnotationsAsync();
            await RefreshContentItemsAsync();
            if (change == DocumentChange.Structure)
            {
                await LoadOutlineAsync();
                await RefreshSignaturesAsync();
            }

            if (_searchQuery.Length > 0)
            {
                await FindAsync(_searchQuery, _searchOptions, true);
            }
        }

        private async Task LoadNavigationAsync()
        {
            await LoadOutlineAsync();
            await RefreshAnnotationsAsync();
            await RefreshSignaturesAsync();
        }

        private IReadOnlyList<SignatureCheck> _signatures = Array.Empty<SignatureCheck>();

        /// <summary>
        /// Checks the document's signatures against what saving would write now, and shows the result above the pages,
        /// so an edit that would break a signature shows straight away.
        /// </summary>
        private async Task RefreshSignaturesAsync()
        {
            if (!Session.Document.IsSigned)
            {
                _signatures = Array.Empty<SignatureCheck>();
                SignatureBar.IsVisible = false;
                return;
            }

            try
            {
                // The document's own save, not a session snapshot, so checking adds no undo step.
                _signatures = await PdfSignatureVerifier.VerifyAsync(await Session.Document.SaveAsync(), Session.Password);
            }
            catch (PdfOperationException)
            {
                _signatures = Array.Empty<SignatureCheck>();
            }

            SignatureText.Text = SignatureSummary.Headline(_signatures);
            SignatureBar.IsVisible = _signatures.Count > 0;
        }

        private async void OnSignatureDetails(object? sender, RoutedEventArgs e)
        {
            if (_signatures.Count == 0)
            {
                return;
            }

            var text = string.Join("\n\n", _signatures.Select((check, i) => (_signatures.Count > 1 ? $"Signature {i + 1}\n" : string.Empty) + SignatureSummary.Describe(check)));
            await MessageDialog.ShowAsync(Owner, text, "Signatures", MessageButtons.Ok, _signatures.Any(c => c.Integrity != SignatureIntegrity.Intact) ? MessageKind.Warning : MessageKind.Information);
        }

        /// <summary>
        /// Signs the document with a digital ID (a certificate with its private key), from the user's certificate
        /// store or a .pfx/.p12 file, as one undoable step.
        /// </summary>
        public async Task SignWithCertificateAsync()
        {
            if (Session.Document.IsSigned)
            {
                await MessageDialog.ShowAsync(Owner, "This document is already signed with a digital ID. Signing it again here would break the existing signature.", "Sign with a digital ID", MessageButtons.Ok, MessageKind.Warning);
                return;
            }

            var stored = DigitalIdStore.ListSigningCertificates();
            X509Certificate2? chosen = null;
            try
            {
                var dialog = new FormDialog(Owner, "Sign with a digital ID", "Sign");
                dialog.AddNote("A digital ID signature shows whether the document changes after signing. Readers trust your identity only when your certificate comes from an authority they trust.");
                var choices = stored.Select(certificate => ((X509Certificate2?)certificate, DigitalIdStore.Describe(certificate)))
                    .Append((null, "A digital ID file (.pfx or .p12)..."))
                    .ToArray();
                var id = dialog.AddChoice("Digital ID", choices, choices[0].Item1);
                var reason = dialog.AddText("Reason (optional)", string.Empty);
                var location = dialog.AddText("Location (optional)", string.Empty);
                var visible = dialog.AddCheck("Show the signature on this page", true);
                if (!await dialog.ShowAsync())
                {
                    return;
                }

                chosen = id() ?? await OpenDigitalIdFileAsync();
                if (chosen is null)
                {
                    return;
                }

                var page = Viewer.CurrentPage;
                PdfRect? box = null;
                if (visible.IsChecked == true)
                {
                    // Bottom right of the displayed page, half an inch in from the edges.
                    var info = Session.Pages[page];
                    box = PageTransform.ToPdf(info, new ViewRect(info.DisplayWidth - 36 - 216, info.DisplayHeight - 36 - 64, 216, 64), 1.0);
                }

                var options = new CertificateSignatureOptions(page, box, reason.Text?.Trim() ?? string.Empty, location.Text?.Trim() ?? string.Empty);
                var certificate = chosen;
                await Viewer.FlushFormAsync();
                await RunAsync("sign the document", async () =>
                {
                    await Session.ReplaceAsync(bytes => new PdfCertificateSigner(_services.Clock).SignAsync(bytes, Session.Password, certificate, options), Session.Password);
                    Message?.Invoke(this, "Signed. Save the file to keep the signature; later changes are saved so they don't break it.");
                });
            }
            finally
            {
                foreach (var certificate in stored)
                {
                    certificate.Dispose();
                }

                if (chosen is not null && !stored.Contains(chosen))
                {
                    chosen.Dispose();
                }
            }
        }

        private async Task<X509Certificate2?> OpenDigitalIdFileAsync()
        {
            if (Owner is not { } owner)
            {
                return null;
            }

            var files = await FileDialogs.OpenFilesAsync(owner, "Choose a digital ID", false, FileTypes.DigitalId, FileTypes.All);
            if (files.Count == 0)
            {
                return null;
            }

            for (var wrong = false; ; wrong = true)
            {
                var password = await FormDialog.AskPasswordAsync(Owner, Path.GetFileName(files[0]), wrong);
                if (password is null)
                {
                    return null;
                }

                try
                {
                    return DigitalIdStore.LoadFile(files[0], password);
                }
                catch (PdfOperationException ex) when (ex.Message.Contains("password", StringComparison.Ordinal))
                {
                    // Ask again, saying the password didn't work.
                }
            }
        }

        private async Task LoadOutlineAsync()
        {
            var reader = new PdfNavigationReader(Session.Document);
            try
            {
                _outline = await reader.GetOutlineAsync();
                Bookmarks.ItemsSource = _outline;
                NoBookmarks.IsVisible = _outline.Count == 0;
            }
            catch (PdfOperationException)
            {
                _outline = Array.Empty<OutlineItem>();
                NoBookmarks.IsVisible = true;
            }

            try
            {
                var labels = await reader.GetPageLabelsAsync();
                foreach (var item in _thumbnails)
                {
                    item.PageLabel = item.Index < labels.Count ? labels[item.Index] : string.Empty;
                }
            }
            catch (PdfOperationException)
            {
                // Thumbnails keep their plain page numbers.
            }
        }

        /// <summary>
        /// Adds a bookmark to the current page, after the selected bookmark (or at the end).
        /// </summary>
        public async Task AddBookmarkAsync()
        {
            var page = Math.Clamp(Viewer.CurrentPage, 0, Math.Max(0, Session.Pages.Count - 1));
            var title = await FormDialog.AskTextAsync(Owner, "Add bookmark", "Title", $"Page {page + 1}");
            if (string.IsNullOrWhiteSpace(title))
            {
                return;
            }

            var selected = SelectedBookmarkPath();
            var path = selected is null ? new[] { _outline.Count } : selected.Take(selected.Count - 1).Append(selected[^1] + 1).ToArray();
            await ApplyOutlineAsync("add the bookmark", OutlineEditor.Insert(_outline, path, new OutlineItem(title.Trim(), page, Array.Empty<OutlineItem>())), path);
        }

        /// <summary>Asks for a new title for the selected bookmark.</summary>
        public async Task RenameBookmarkAsync()
        {
            if (SelectedBookmarkPath() is not { } path)
            {
                return;
            }

            var item = OutlineEditor.Get(_outline, path);
            var title = await FormDialog.AskTextAsync(Owner, "Rename bookmark", "Title", item.Title);
            if (!string.IsNullOrWhiteSpace(title) && title.Trim() != item.Title)
            {
                await ApplyOutlineAsync("rename the bookmark", OutlineEditor.Replace(_outline, path, item with { Title = title.Trim() }), path);
            }
        }

        /// <summary>Points the selected bookmark at the page now shown.</summary>
        public async Task SetBookmarkToCurrentPageAsync()
        {
            if (SelectedBookmarkPath() is { } path)
            {
                var item = OutlineEditor.Get(_outline, path);
                var page = Math.Clamp(Viewer.CurrentPage, 0, Math.Max(0, Session.Pages.Count - 1));
                await ApplyOutlineAsync("change the bookmark", OutlineEditor.Replace(_outline, path, item with { PageIndex = page }), path);
            }
        }

        /// <summary>Deletes the selected bookmark, asking first when it has bookmarks inside it.</summary>
        public async Task DeleteBookmarkAsync()
        {
            if (SelectedBookmarkPath() is not { } path)
            {
                return;
            }

            var item = OutlineEditor.Get(_outline, path);
            if (item.Children.Count > 0
                && await MessageDialog.ShowAsync(Owner, $"Delete \"{item.Title}\" and the {item.Children.Count} bookmarks inside it?", "Delete bookmark", MessageButtons.YesNo, MessageKind.Question) != MessageResult.Yes)
            {
                return;
            }

            await ApplyOutlineAsync("delete the bookmark", OutlineEditor.Remove(_outline, path), null);
        }

        /// <summary>Moves the selected bookmark up (-1) or down (+1) among the bookmarks at its level.</summary>
        public Task MoveBookmarkAsync(int offset) => ReshapeBookmarkAsync(path => OutlineEditor.Move(_outline, path, offset));

        /// <summary>Puts the selected bookmark inside the one above it.</summary>
        public Task IndentBookmarkAsync() => ReshapeBookmarkAsync(path => OutlineEditor.Indent(_outline, path));

        /// <summary>Moves the selected bookmark out of the one it is inside.</summary>
        public Task OutdentBookmarkAsync() => ReshapeBookmarkAsync(path => OutlineEditor.Outdent(_outline, path));

        /// <summary>
        /// Compares this document with another PDF and opens a copy of the newer one with a comment on each
        /// difference, so the Comments pane lists them and moves to each one.
        /// </summary>
        public async Task CompareWithFileAsync()
        {
            if (Owner is not { } owner)
            {
                return;
            }

            var files = await FileDialogs.OpenFilesAsync(owner, "Compare with", false, FileTypes.Pdf);
            if (files.Count == 0)
            {
                return;
            }

            var otherName = Path.GetFileName(files[0]);
            var dialog = new FormDialog(Owner, "Compare files", "Compare");
            dialog.AddNote($"Comparing {Session.DisplayName} with {otherName}.");
            var thisIsOlder = dialog.AddChoice("This document is the", new[] { (true, "Older version"), (false, "Newer version") }, true);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var other = await SourceFileLoader.LoadAsync(files[0], wrong => FormDialog.AskPasswordAsync(Owner, otherName, wrong));
            if (other is null)
            {
                return;
            }

            await Viewer.FlushFormAsync();
            await RunAsync("compare the files", async () =>
            {
                Message?.Invoke(this, "Comparing...");
                var mine = new SourcePdf(await Session.Document.SaveAsync(), Session.Password);
                var (older, newer) = thisIsOlder() ? (mine, other) : (other, mine);
                var newerName = thisIsOlder() ? otherName : Session.DisplayName;
                var changes = await PdfComparer.CompareAsync(older.Bytes, older.Password, newer.Bytes, newer.Password);
                if (changes.Count == 0)
                {
                    Message?.Invoke(this, "No differences found: the text and the look of every page match.");
                    return;
                }

                var marked = await new PdfComparer(_services.Clock).MarkUpAsync(newer.Bytes, newer.Password, changes, "Compare");
                OpenNamedDocumentRequested?.Invoke(this, new NamedPdf(new SourcePdf(marked, newer.Password), $"Comparison of {Path.GetFileNameWithoutExtension(newerName)}.pdf"));
                string Count(ChangeKind kind, string label) => changes.Count(c => c.Kind == kind) is var n && n > 0 ? $"{n} {label}" : string.Empty;
                var summary = string.Join(", ", new[] { Count(ChangeKind.Changed, "changed"), Count(ChangeKind.Added, "added"), Count(ChangeKind.Deleted, "deleted"), Count(ChangeKind.Appearance, "that look different") }.Where(part => part.Length > 0));
                Message?.Invoke(this, $"Found {changes.Count} difference{(changes.Count == 1 ? string.Empty : "s")} ({summary}). They are comments in the new tab: open the Comments pane to go through them.");
            });
        }

        /// <summary>
        /// Makes the document smaller as one undoable step, after the person picks how much image detail to keep.
        /// </summary>
        public async Task ReduceSizeAsync()
        {
            var dialog = new FormDialog(Owner, "Reduce file size", "Reduce");
            var levels = new (ReduceSizeOptions Value, string Text)[]
            {
                (ReduceSizeOptions.Smallest, "Smallest file (images at 100 ppi)"),
                (ReduceSizeOptions.Balanced, "Balanced (images at 150 ppi)"),
                (ReduceSizeOptions.BetterImages, "Better images (200 ppi)"),
            };
            var level = dialog.AddChoice("Image detail", levels, ReduceSizeOptions.Balanced);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var options = level();
            if (!await ConfirmRewriteAsync("Reduce file size"))
            {
                return;
            }

            await RunAsync("reduce the file size", async () =>
            {
                ReduceSizeResult? result = null;
                await Session.ReplaceAsync(
                    async bytes =>
                    {
                        result = await new PdfSizeReducer().ReduceAsync(bytes, Session.Password, options);
                        return result.Bytes;
                    },
                    Session.Password);
                Message?.Invoke(this, result is { IsSmaller: true }
                    ? $"Reduced from {FileSizeText.Format(result.OriginalLength)} to {FileSizeText.Format(result.Bytes.LongLength)} ({FileSizeText.PercentSaved(result.OriginalLength, result.Bytes.LongLength)}% smaller). Save to keep it."
                    : "The file is already about as small as it can be made.");
            });
        }

        /// <summary>
        /// Lets the person edit the page labels (the numbering shown instead of plain page numbers), then writes them
        /// as one undoable step.
        /// </summary>
        public async Task EditPageLabelsAsync()
        {
            IReadOnlyList<PageLabelRange> ranges = Array.Empty<PageLabelRange>();
            await RunAsync("read the page labels", async () =>
                ranges = await PdfStructureEditor.GetPageLabelsAsync(await Session.Document.SaveAsync(), Session.Password));
            var updated = await PageLabelsDialog.ShowAsync(Owner, ranges, Session.Pages.Count, TargetPages());
            if (updated is null)
            {
                return;
            }

            if (!await ConfirmRewriteAsync("Page labels"))
            {
                return;
            }

            await RunAsync("change the page labels", async () =>
            {
                await Session.ReplaceAsync(bytes => PdfStructureEditor.SetPageLabelsAsync(bytes, updated, Session.Password), Session.Password);
                Message?.Invoke(this, "Page labels updated.");
            });
        }

        private async Task ReshapeBookmarkAsync(Func<IReadOnlyList<int>, (IReadOnlyList<OutlineItem> Tree, IReadOnlyList<int> Path)> change)
        {
            if (SelectedBookmarkPath() is not { } path)
            {
                return;
            }

            var (tree, newPath) = change(path);
            if (!ReferenceEquals(tree, _outline))
            {
                await ApplyOutlineAsync("move the bookmark", tree, newPath);
            }
        }

        private IReadOnlyList<int>? SelectedBookmarkPath() =>
            Bookmarks.SelectedItem is OutlineItem item ? OutlineEditor.PathOf(_outline, item) : null;

        /// <summary>Writes the new bookmarks as one undoable step, then selects the bookmark at <paramref name="select"/>.</summary>
        private async Task ApplyOutlineAsync(string action, IReadOnlyList<OutlineItem> tree, IReadOnlyList<int>? select)
        {
            if (!await ConfirmRewriteAsync("Bookmarks"))
            {
                return;
            }

            await RunAsync(action, () => Session.ReplaceAsync(bytes => PdfStructureEditor.SetOutlineAsync(bytes, tree, Session.Password), Session.Password));
            if (select is not null)
            {
                try
                {
                    _selectingBookmark = true;
                    Bookmarks.SelectedItem = OutlineEditor.Get(_outline, select);
                }
                catch (ArgumentOutOfRangeException)
                {
                    // The edit didn't take; nothing to select.
                }
                finally
                {
                    _selectingBookmark = false;
                }
            }

            Bookmarks.Focus();
        }

        private async Task RefreshAnnotationsAsync()
        {
            try
            {
                _annotations = await new PdfAnnotationEditor(Session.Document, _services.Clock).GetAnnotationsAsync();
            }
            catch (PdfOperationException)
            {
                _annotations = Array.Empty<AnnotationInfo>();
            }

            Comments.ItemsSource = _annotations;
            NoComments.IsVisible = _annotations.Count == 0;
            Viewer.SetAnnotations(_annotations);
        }

        private void BuildThumbnails()
        {
            var width = _organizing ? GridThumbnailWidth : ListThumbnailWidth;
            foreach (var item in _thumbnails)
            {
                item.Release();
            }

            _thumbnails.Clear();
            foreach (var page in Session.Pages)
            {
                var height = width * page.DisplayHeight / Math.Max(1, page.DisplayWidth);
                _thumbnails.Add(new ThumbnailItem(page.Index, width, Math.Min(height, width * 3)));
            }

            SyncThumbnailSelection();
            QueueThumbnailUpdate();
        }

        private void OnThumbnailsLoaded(object? sender, RoutedEventArgs e)
        {
            if (_thumbnailScroller is not null)
            {
                return;
            }

            _thumbnailScroller = Thumbnails.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (_thumbnailScroller is not null)
            {
                _thumbnailScroller.ScrollChanged += (_, _) => QueueThumbnailUpdate();
            }

            QueueThumbnailUpdate();
        }

        /// <summary>Works out which thumbnails to render once layout settles; many scroll events become one update.</summary>
        private void QueueThumbnailUpdate()
        {
            if (_thumbnailUpdateQueued)
            {
                return;
            }

            _thumbnailUpdateQueued = true;
            Dispatcher.UIThread.Post(UpdateThumbnails, DispatcherPriority.Background);
        }

        /// <summary>
        /// Queues thumbnails on screen (first) and up to a screen away for rendering, and frees the images of those
        /// more than a few screens away.
        /// </summary>
        private void UpdateThumbnails()
        {
            _thumbnailUpdateQueued = false;
            var scroller = _thumbnailScroller;
            if (scroller is null || !Thumbnails.IsEffectivelyVisible || scroller.Bounds.Height <= 0)
            {
                _thumbnailQueue = new List<ThumbnailItem>();
                return;
            }

            var viewport = new Rect(scroller.Bounds.Size);
            var preload = viewport.Inflate(new Thickness(0, viewport.Height));
            var keep = viewport.Inflate(new Thickness(0, viewport.Height * 4));
            var visible = new List<ThumbnailItem>();
            var near = new List<ThumbnailItem>();
            foreach (var item in _thumbnails)
            {
                if (Thumbnails.ContainerFromItem(item) is not ListBoxItem { IsVisible: true } container
                    || container.TranslatePoint(new Point(0, 0), scroller) is not { } corner)
                {
                    item.Release();
                    continue;
                }

                var bounds = new Rect(corner, container.Bounds.Size);
                if (bounds.Intersects(viewport))
                {
                    if (item.NeedsImage)
                    {
                        visible.Add(item);
                    }
                }
                else if (bounds.Intersects(preload))
                {
                    if (item.NeedsImage)
                    {
                        near.Add(item);
                    }
                }
                else if (!bounds.Intersects(keep))
                {
                    item.Release();
                }
            }

            visible.AddRange(near);
            _thumbnailQueue = visible;
            if (!_thumbnailPumpRunning && _thumbnailQueue.Count > 0)
            {
                _ = PumpThumbnailsAsync();
            }
        }

        /// <summary>
        /// Renders queued thumbnails one at a time, so the page viewer's own renders are never stuck behind a long
        /// batch of thumbnails. Scrolling replaces the queue, so thumbnails scrolled past are skipped.
        /// </summary>
        private async Task PumpThumbnailsAsync()
        {
            _thumbnailPumpRunning = true;
            try
            {
                while (_thumbnailQueue.Count > 0)
                {
                    var item = _thumbnailQueue[0];
                    _thumbnailQueue.RemoveAt(0);
                    if (item.NeedsImage && _thumbnails.Contains(item))
                    {
                        await LoadThumbnailAsync(item);
                    }
                }
            }
            finally
            {
                _thumbnailPumpRunning = false;
            }
        }

        private async Task LoadThumbnailAsync(ThumbnailItem item)
        {
            var session = Session;
            if (item.Index >= session.Pages.Count)
            {
                return;
            }

            try
            {
                var info = session.Pages[item.Index];
                var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
                var ppp = item.Width * scaling / info.DisplayWidth;
                var (width, height) = PdfiumDocument.PixelSize(info, ppp);
                var pixels = await session.Document.RenderAsync(item.Index, ppp, new PixelRegion(0, 0, width, height), new PdfRenderOptions());
                if (_thumbnails.Contains(item))
                {
                    item.Image = BitmapConversion.ToBitmap(pixels);
                }
            }
            catch (Exception ex) when (ex is PdfOperationException or ObjectDisposedException or InvalidOperationException or ArgumentOutOfRangeException)
            {
                // The page went away (deleted, or the document closed) before its thumbnail rendered.
            }
        }

        private void SyncThumbnailSelection()
        {
            if (_organizing)
            {
                return;
            }

            var page = Viewer.CurrentPage;
            if (page < 0 || page >= _thumbnails.Count)
            {
                return;
            }

            var item = _thumbnails[page];
            if (Thumbnails.SelectedItems?.Count == 1 && ReferenceEquals(Thumbnails.SelectedItem, item))
            {
                return;
            }

            _syncingSelection = true;
            try
            {
                Thumbnails.SelectedItem = item;
                Thumbnails.ScrollIntoView(item);
            }
            finally
            {
                _syncingSelection = false;
            }
        }

        private void OnThumbnailSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_syncingSelection || _organizing || Thumbnails.SelectedItems?.Count != 1 || Thumbnails.SelectedItem is not ThumbnailItem item)
            {
                return;
            }

            Viewer.GoToPage(item.Index);
        }

        private void OnThumbnailOpen(object? sender, TappedEventArgs e)
        {
            if (_organizing && ItemFrom(e.Source) is { } item)
            {
                SetOrganizing(false);
                GoToPage(item.Index);
            }
        }

        private async void OnThumbnailKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete)
            {
                e.Handled = true;
                var pages = SelectedPages();
                if (pages.Count > 0)
                {
                    await DeletePagesAsync(pages);
                }
            }
        }

        private void OnThumbnailPress(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(Thumbnails).Properties.IsLeftButtonPressed)
            {
                return;
            }

            _dragStart = e.GetPosition(Thumbnails);
            var item = ItemFrom(e.Source);
            _dragPress = item is null ? null : e;
            _pressedSelected = null;

            // Pressing an already selected page without modifiers keeps the whole selection, so several pages can be
            // dragged at once. A plain click (no drag) still selects just that page, on release.
            if (item is not null && Thumbnails.SelectedItems?.Contains(item) == true && Thumbnails.SelectedItems.Count > 1 && e.KeyModifiers == KeyModifiers.None)
            {
                _pressedSelected = item;
                e.Handled = true;
                Thumbnails.Focus();
            }
        }

        private void OnThumbnailRelease(object? sender, PointerReleasedEventArgs e)
        {
            if (_pressedSelected is { } item)
            {
                _pressedSelected = null;
                Thumbnails.SelectedItems?.Clear();
                Thumbnails.SelectedItem = item;
            }

            _dragPress = null;
        }

        private async void OnThumbnailDrag(object? sender, PointerEventArgs e)
        {
            if (_dragPress is not { } press || !e.GetCurrentPoint(Thumbnails).Properties.IsLeftButtonPressed)
            {
                return;
            }

            var position = e.GetPosition(Thumbnails);
            if (Math.Abs(position.X - _dragStart.X) < DragDistance && Math.Abs(position.Y - _dragStart.Y) < DragDistance)
            {
                return;
            }

            _dragPress = null;
            _pressedSelected = null;
            var pages = SelectedPages().ToArray();
            if (pages.Length > 0)
            {
                var data = new DataTransfer();
                data.Add(DataTransferItem.Create(PageDragFormat, pages));
                await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Move);
            }
        }

        private void OnThumbnailDragOver(object? sender, DragEventArgs e)
        {
            if (e.DataTransfer.Contains(PageDragFormat))
            {
                e.DragEffects = DragDropEffects.Move;
            }
            else if (DroppedFiles(e).Any(SourceFileLoader.IsSupported))
            {
                e.DragEffects = DragDropEffects.Copy;
            }
            else
            {
                e.DragEffects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private async void OnThumbnailDrop(object? sender, DragEventArgs e)
        {
            e.Handled = true;
            var gap = DropGap(e);
            if (e.DataTransfer.TryGetValue(PageDragFormat) is { } pages)
            {
                var destination = PageOrderCalculator.MoveDestination(pages, gap);
                var order = PageOrderCalculator.ApplyMove(Session.Pages.Count, pages, destination);
                if (order.Select((page, index) => page == index).All(same => same))
                {
                    return;
                }

                await RunAsync("move the pages", () => Session.ModifyAsync(() => new PdfPageEditor(Session.Document).MoveAsync(pages, destination), DocumentChange.Structure));
            }
            else
            {
                await InsertFilesAsync(DroppedFiles(e).Where(SourceFileLoader.IsSupported).ToArray(), gap);
            }
        }

        private static IEnumerable<string> DroppedFiles(DragEventArgs e) =>
            (e.DataTransfer.TryGetFiles() ?? Array.Empty<IStorageItem>()).Select(f => f.TryGetLocalPath()).OfType<string>();

        /// <summary>The gap between pages under the pointer: before the page if over its first half, after it otherwise.</summary>
        private int DropGap(DragEventArgs e)
        {
            var item = ItemFrom(Thumbnails.InputHitTest(e.GetPosition(Thumbnails)));
            if (item is null || Thumbnails.ContainerFromItem(item) is not ListBoxItem container)
            {
                return _thumbnails.Count;
            }

            var point = e.GetPosition(container);
            var after = _organizing ? point.X > container.Bounds.Width / 2 : point.Y > container.Bounds.Height / 2;
            return item.Index + (after ? 1 : 0);
        }

        private async Task InsertFilesAsync(IReadOnlyList<string> files, int index)
        {
            if (files.Count == 0)
            {
                return;
            }

            await RunAsync("insert the pages", async () =>
            {
                var sources = new List<SourcePdf>();
                foreach (var file in files)
                {
                    var source = await SourceFileLoader.LoadAsync(file, wrong => FormDialog.AskPasswordAsync(Owner, Path.GetFileName(file), wrong));
                    if (source is not null)
                    {
                        sources.Add(source);
                    }
                }

                if (sources.Count == 0)
                {
                    return;
                }

                var editor = new PdfPageEditor(Session.Document);
                await Session.ModifyAsync(
                    async () =>
                    {
                        var at = Math.Clamp(index, 0, Session.Document.PageCount);
                        foreach (var source in sources)
                        {
                            at += await editor.InsertFromAsync(source.Bytes, source.Password, null, at);
                        }
                    },
                    DocumentChange.Structure);
            });
        }

        private void OnRotateSelectedRight(object? sender, RoutedEventArgs e) => _ = RotateAsync(1);

        private void OnRotateSelectedLeft(object? sender, RoutedEventArgs e) => _ = RotateAsync(-1);

        private void OnInsertBlankAfterSelected(object? sender, RoutedEventArgs e) => _ = InsertBlankPageAsync();

        private void OnInsertFromFileAfterSelected(object? sender, RoutedEventArgs e) => _ = InsertFromFileAsync();

        private void OnExtractSelected(object? sender, RoutedEventArgs e) => _ = ExtractPagesAsync(SelectedPages());

        private void OnDeleteSelected(object? sender, RoutedEventArgs e) => _ = DeletePagesAsync(SelectedPages());

        private void OnBookmarkKeyDown(object? sender, KeyEventArgs e)
        {
            var alt = e.KeyModifiers == KeyModifiers.Alt;
            Task? command = (e.Key, alt) switch
            {
                (Key.F2, false) => RenameBookmarkAsync(),
                (Key.Delete, false) => DeleteBookmarkAsync(),
                (Key.Insert, false) => AddBookmarkAsync(),
                (Key.Up, true) => MoveBookmarkAsync(-1),
                (Key.Down, true) => MoveBookmarkAsync(1),
                (Key.Right, true) => IndentBookmarkAsync(),
                (Key.Left, true) => OutdentBookmarkAsync(),
                _ => null,
            };
            if (command is not null)
            {
                e.Handled = true;
                _ = command;
            }
        }

        private void OnAddBookmark(object? sender, RoutedEventArgs e) => _ = AddBookmarkAsync();

        private void OnRenameBookmark(object? sender, RoutedEventArgs e) => _ = RenameBookmarkAsync();

        private void OnSetBookmarkPage(object? sender, RoutedEventArgs e) => _ = SetBookmarkToCurrentPageAsync();

        private void OnDeleteBookmark(object? sender, RoutedEventArgs e) => _ = DeleteBookmarkAsync();

        private void OnMoveBookmarkUp(object? sender, RoutedEventArgs e) => _ = MoveBookmarkAsync(-1);

        private void OnMoveBookmarkDown(object? sender, RoutedEventArgs e) => _ = MoveBookmarkAsync(1);

        private void OnIndentBookmark(object? sender, RoutedEventArgs e) => _ = IndentBookmarkAsync();

        private void OnOutdentBookmark(object? sender, RoutedEventArgs e) => _ = OutdentBookmarkAsync();

        private void OnPageLabels(object? sender, RoutedEventArgs e) => _ = EditPageLabelsAsync();

        private void OnBookmarkSelected(object? sender, SelectionChangedEventArgs e)
        {
            // Selecting the bookmark an edit just changed shouldn't jump away from the page being worked on.
            if (!_selectingBookmark && Bookmarks.SelectedItem is OutlineItem { PageIndex: { } page })
            {
                Viewer.GoToPage(page);
            }
        }

        private void SyncCommentSelection()
        {
            _syncingSelection = true;
            try
            {
                Comments.SelectedItem = Viewer.SelectedAnnotation;
                if (Viewer.SelectedAnnotation is not null)
                {
                    Comments.ScrollIntoView(Viewer.SelectedAnnotation);
                }
            }
            finally
            {
                _syncingSelection = false;
            }
        }

        private void OnCommentSelected(object? sender, SelectionChangedEventArgs e)
        {
            if (_syncingSelection || Comments.SelectedItem is not AnnotationInfo annotation)
            {
                return;
            }

            Viewer.SelectAnnotation(annotation);
            Viewer.ScrollIntoView(annotation.PageIndex, annotation.Rect);
        }

        private async Task EditSelectedCommentAsync()
        {
            if (Comments.SelectedItem is AnnotationInfo annotation)
            {
                await EditCommentAsync(annotation);
            }
        }

        private async void OnCommentKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete && Comments.SelectedItem is AnnotationInfo annotation)
            {
                e.Handled = true;
                await DeleteCommentAsync(annotation);
            }
        }

        private async void OnEditComment(object? sender, RoutedEventArgs e) => await EditSelectedCommentAsync();

        private async void OnDeleteComment(object? sender, RoutedEventArgs e)
        {
            if (Comments.SelectedItem is AnnotationInfo annotation)
            {
                await DeleteCommentAsync(annotation);
            }
        }

        private async Task EditCommentAsync(AnnotationInfo annotation)
        {
            var text = await FormDialog.AskTextAsync(Owner, "Edit comment", $"{annotation.Subtype} on page {annotation.PageIndex + 1}", annotation.Contents, multiline: true, allowEmpty: true);
            if (text is null || text == annotation.Contents)
            {
                return;
            }

            if (annotation.Subtype == "Text box")
            {
                // A text box shows its text on the page, so its drawing is redrawn with the new words.
                if (!await ConfirmRewriteAsync("Edit text box"))
                {
                    return;
                }

                await RunAsync("edit the text box", () => Session.ReplaceAsync(
                    bytes => CommentWriter().SetTextAsync(bytes, Session.Password, annotation.PageIndex, annotation.AnnotationIndex, text),
                    Session.Password));
                return;
            }

            await RunAsync("edit the comment", () => Session.ModifyAsync(
                () => new PdfAnnotationEditor(Session.Document, _services.Clock).SetContentsAsync(annotation.PageIndex, annotation.AnnotationIndex, text),
                DocumentChange.Content));
        }

        private async void OnRestyleComment(object? sender, RoutedEventArgs e)
        {
            if (Comments.SelectedItem is AnnotationInfo annotation)
            {
                await RestyleCommentAsync(annotation);
            }
        }

        /// <summary>Changes a comment's color, line width and opacity, and a text box's text color and size.</summary>
        private async Task RestyleCommentAsync(AnnotationInfo annotation)
        {
            if (annotation.Subtype == "Stamp")
            {
                await MessageDialog.ShowAsync(Owner, "Stamps, signatures and images keep their look. Delete the stamp and add another instead.", "Change style", MessageButtons.Ok, MessageKind.Information);
                return;
            }

            var textBox = annotation.Subtype == "Text box";
            var current = new CommentStyle(MarkupColor.Red, textBox ? 1 : 2, 1, MarkupColor.Black, 12);
            try
            {
                current = await PdfCommentWriter.ReadStyleAsync(await Session.GetBytesAsync(), Session.Password, annotation.PageIndex, annotation.AnnotationIndex, current);
            }
            catch (PdfOperationException)
            {
                // The dialog then starts from the defaults; applying it reports the problem properly.
            }

            var dialog = new FormDialog(Owner, "Change style", "Apply");
            var color = dialog.AddChoice(textBox ? "Border color" : "Color", ColorsWith(current.Color), current.Color);
            var width = dialog.AddNumber(textBox ? "Border width (0 for none)" : "Line width", Math.Clamp(current.LineWidth, 0, 20), 0, 20, "Points");
            var opacity = dialog.AddNumber("Opacity", Math.Clamp(Math.Round(current.Opacity * 100), 10, 100), 10, 100, "Percent");
            Func<MarkupColor> textColor = () => current.TextColor;
            Func<double> fontSize = () => current.FontSize;
            if (textBox)
            {
                textColor = dialog.AddChoice("Text color", ColorsWith(current.TextColor), current.TextColor);
                fontSize = dialog.AddNumber("Text size", Math.Clamp(current.FontSize, 4, 72), 4, 72, "Points");
            }

            if (!await dialog.ShowAsync())
            {
                return;
            }

            var style = new CommentStyle(color(), width(), opacity() / 100, textColor(), fontSize());
            if (!await ConfirmRewriteAsync("Change style"))
            {
                return;
            }

            await RunAsync("change the style", () => Session.ReplaceAsync(
                bytes => CommentWriter().RestyleAsync(bytes, Session.Password, annotation.PageIndex, annotation.AnnotationIndex, style),
                Session.Password));
        }

        /// <summary>The style colors, with the given color first as "Current color" when it isn't one of them.</summary>
        private static IReadOnlyList<(MarkupColor Value, string Text)> ColorsWith(MarkupColor current) =>
            StyleColors.Any(c => c.Value == current) ? StyleColors : StyleColors.Prepend((current, "Current color")).ToList();

        private async Task DeleteCommentAsync(AnnotationInfo? annotation)
        {
            if (annotation is null)
            {
                return;
            }

            await RunAsync("delete the comment", () => Session.ModifyAsync(
                () => new PdfAnnotationEditor(Session.Document, _services.Clock).RemoveAsync(annotation.PageIndex, annotation.AnnotationIndex),
                DocumentChange.Content));
        }

        private async void OnLinkActivated(object? sender, PageLink link)
        {
            if (link.TargetPageIndex is { } page)
            {
                Viewer.GoToPage(page);
                return;
            }

            if (link.Uri is not { } uri || !Uri.TryCreate(uri, UriKind.Absolute, out var target) || target.Scheme is not ("http" or "https" or "mailto"))
            {
                return;
            }

            var answer = await MessageDialog.ShowAsync(Owner, $"Open this link?\n\n{uri}", "Open link", MessageButtons.OkCancel, MessageKind.Question);
            if (answer == MessageResult.Ok && TopLevel.GetTopLevel(this) is { } top)
            {
                await top.Launcher.LaunchUriAsync(target);
            }
        }

        private async void OnGesture(object? sender, ToolGesture gesture) => await RunAsync("apply the tool", () => ApplyGestureAsync(gesture));

        private async Task ApplyGestureAsync(ToolGesture gesture)
        {
            var settings = _services.Settings;
            var author = settings.AuthorName;
            var page = gesture.PageIndex;
            var annotations = new PdfAnnotationEditor(Session.Document, _services.Clock);
            var shapeColor = ParseColor(settings.ShapeColor, MarkupColor.Red);
            switch (gesture.Tool)
            {
                case EditorTool.Highlight:
                case EditorTool.Underline:
                case EditorTool.StrikeOut:
                    var kind = gesture.Tool switch
                    {
                        EditorTool.Highlight => MarkupKind.Highlight,
                        EditorTool.Underline => MarkupKind.Underline,
                        _ => MarkupKind.StrikeOut,
                    };
                    var markupColor = kind == MarkupKind.Highlight ? ParseColor(settings.HighlightColor, MarkupColor.Yellow) : shapeColor;
                    await Session.ModifyAsync(() => annotations.AddMarkupAsync(page, kind, gesture.LineRects, markupColor, author), DocumentChange.Content);
                    break;
                case EditorTool.Note:
                    var note = await FormDialog.AskTextAsync(Owner, "Add note", "Note", multiline: true);
                    if (note is not null)
                    {
                        await Session.ModifyAsync(() => annotations.AddNoteAsync(page, gesture.Start, note, MarkupColor.Yellow, author), DocumentChange.Content);
                    }

                    break;
                case EditorTool.Draw:
                    await Session.ModifyAsync(() => annotations.AddInkAsync(page, new[] { gesture.Points }, ParseColor(settings.InkColor, MarkupColor.Blue), settings.InkWidth, author), DocumentChange.Content);
                    break;
                case EditorTool.Rectangle:
                case EditorTool.Ellipse:
                    var shape = gesture.Tool == EditorTool.Rectangle ? ShapeKind.Rectangle : ShapeKind.Ellipse;
                    await Session.ModifyAsync(() => annotations.AddShapeAsync(page, shape, gesture.PdfRect, shapeColor, 2, author), DocumentChange.Content);
                    break;
                case EditorTool.Line:
                case EditorTool.Arrow:
                    await Session.ModifyAsync(() => annotations.AddLineAsync(page, gesture.Start, gesture.End, gesture.Tool == EditorTool.Arrow, shapeColor, 2, author), DocumentChange.Content);
                    break;
                case EditorTool.AddText:
                    await AddTextAsync(gesture, settings);
                    break;
                case EditorTool.TextBox:
                case EditorTool.Callout:
                    await AddTextBoxAsync(gesture, settings, shapeColor);
                    break;
                case EditorTool.Cloud:
                    var cloud = gesture.PdfRect;
                    if (!await ConfirmRewriteAsync("Add cloud"))
                    {
                        return;
                    }

                    await Session.ReplaceAsync(bytes => CommentWriter().AddCloudAsync(bytes, Session.Password, page, cloud, shapeColor, 1.5, author), Session.Password);
                    break;
                case EditorTool.Stamp:
                    await AddStampAsync(gesture, author);
                    break;
                case EditorTool.FormField:
                    await AddFormFieldAsync(gesture);
                    break;
                case EditorTool.Signature:
                    await PlaceSignatureAsync(gesture);
                    break;
                case EditorTool.Image:
                    await PlaceImageAsync(gesture);
                    break;
            }
        }

        private PdfCommentWriter CommentWriter() => new(_services.Clock);

        /// <summary>
        /// For a signed document, asks before a change that rewrites the whole file, which breaks its signatures.
        /// Changes PDF Pro 9000 can add to the end of the file (filling in fields, most comments) don't ask.
        /// </summary>
        /// <returns>True when the change may go ahead.</returns>
        private async Task<bool> ConfirmRewriteAsync(string title) =>
            !Session.Document.IsSigned
            || await MessageDialog.ShowAsync(
                Owner,
                "This document is signed. This change rewrites the whole file, so its signatures will no longer be valid.\n\nMake the change anyway?",
                title,
                MessageButtons.YesNo,
                MessageKind.Warning) == MessageResult.Yes;

        private static readonly IReadOnlyList<(FormFieldKind Value, string Text)> FieldKinds = new[]
        {
            (FormFieldKind.Text, "Text"),
            (FormFieldKind.MultilineText, "Text, several lines"),
            (FormFieldKind.CheckBox, "Check box"),
            (FormFieldKind.RadioButton, "Radio button"),
            (FormFieldKind.Dropdown, "Dropdown"),
            (FormFieldKind.ListBox, "List"),
        };

        private FormFieldKind _lastFieldKind = FormFieldKind.Text;

        /// <summary>
        /// Finds where this flat form expects input (blanks, labeled lines, empty boxes, check box squares) and, once
        /// the person agrees, adds fields there as one undoable step.
        /// </summary>
        public async Task DetectFormFieldsAsync()
        {
            IReadOnlyList<FormFieldSpec>? found = null;
            var version = 0;
            await RunAsync("look for form fields", async () =>
            {
                // Taken after GetBytesAsync, which commits a value just typed into a field and so counts as a change.
                var bytes = await Session.GetBytesAsync();
                version = Session.Version;
                var existing = await PdfFormFieldWriter.ListPlacesAsync(bytes, Session.Password);
                found = await PdfFormDetection.DetectAsync(Session.Document, existing);
            });
            if (found is null)
            {
                return;
            }

            if (found.Count == 0)
            {
                await MessageDialog.ShowAsync(Owner, "No places for fields were found. Use Forms > Add form field to draw them.", "Detect form fields");
                return;
            }

            var counts = string.Join(", ", found.GroupBy(f => f.Kind).Select(g => $"{g.Count()} {FieldKinds.First(k => k.Value == g.Key).Text.ToLower(CultureInfo.CurrentCulture)}"));
            var question = $"Found {found.Count} places for fields ({counts}). Add them?\n\nEach field is named from the text next to it. Afterwards, Forms > Edit form fields renames or removes them.";
            if (await MessageDialog.ShowAsync(Owner, question, "Detect form fields", MessageButtons.YesNo) != MessageResult.Yes)
            {
                return;
            }

            // The fields point at pages and places as they were when detection ran; if anything changed meanwhile
            // (pages deleted, rotated or reordered), they could land in the wrong places.
            if (Session.Version != version)
            {
                await MessageDialog.ShowAsync(Owner, "The document changed while looking for fields, so none were added. Choose Detect form fields again.", "Detect form fields");
                return;
            }

            var fields = found;
            await RunAsync("add the form fields", async () =>
            {
                await Session.ReplaceAsync(bytes => PdfFormFieldWriter.AddAsync(bytes, Session.Password, fields), Session.Password);
                Message?.Invoke(this, $"Added {fields.Count} form fields.");
            });
        }

        /// <summary>Adds one field where the person dragged (or clicked) with the form field tool.</summary>
        private async Task AddFormFieldAsync(ToolGesture gesture)
        {
            var dialog = new FormDialog(Owner, "Add form field", "Add");
            var kind = dialog.AddChoice("Kind", FieldKinds, _lastFieldKind);
            var name = dialog.AddText("Name", string.Empty, hint: "For a radio button, the name of its group");
            var choices = dialog.AddText("Choices", string.Empty, multiline: true, hint: "Dropdowns and lists: one choice per line");
            var radioValue = dialog.AddText("Radio value", string.Empty, hint: "Radio buttons: what choosing this button means, such as Yes");
            var tooltip = dialog.AddText("Help text", string.Empty, hint: "Optional, shown when pointing at the field");
            var required = dialog.AddCheck("Required", false);
            dialog.Validate = () => kind() is FormFieldKind.Dropdown or FormFieldKind.ListBox && Lines(choices.Text).Count == 0
                ? "Enter the choices, one per line."
                : null;
            if (!await dialog.ShowAsync())
            {
                return;
            }

            _lastFieldKind = kind();
            var page = gesture.PageIndex;
            var rect = gesture.PdfRect;
            if (rect.IsEmpty)
            {
                var (width, height) = _lastFieldKind switch
                {
                    FormFieldKind.CheckBox or FormFieldKind.RadioButton => (14.0, 14.0),
                    FormFieldKind.MultilineText => (250.0, 80.0),
                    FormFieldKind.ListBox => (150.0, 60.0),
                    _ => (150.0, 20.0),
                };
                rect = PageTransform.ToPdf(Session.Pages[page], new ViewRect(gesture.DisplayRect.X, gesture.DisplayRect.Y, width, height), 1.0);
            }

            var spec = new FormFieldSpec(_lastFieldKind, name.Text ?? string.Empty, page, rect)
            {
                Options = Lines(choices.Text),
                RadioValue = string.IsNullOrWhiteSpace(radioValue.Text) ? "Choice" : radioValue.Text.Trim(),
                Tooltip = tooltip.Text ?? string.Empty,
                Required = required.IsChecked == true,
            };
            await RunAsync("add the field", () => Session.ReplaceAsync(bytes => PdfFormFieldWriter.AddAsync(bytes, Session.Password, new[] { spec }), Session.Password));
        }

        /// <summary>Lets the person pick a field, then rename it, change its settings or remove it.</summary>
        public async Task EditFormFieldsAsync()
        {
            IReadOnlyList<FormFieldInfo>? fields = null;
            await RunAsync("read the form fields", async () => fields = await PdfFormFieldWriter.ListAsync(await Session.GetBytesAsync(), Session.Password));
            if (fields is null)
            {
                return;
            }

            if (fields.Count == 0)
            {
                await MessageDialog.ShowAsync(Owner, "This document has no form fields. Use Forms > Detect form fields or Forms > Add form field to make some.", "Edit form fields");
                return;
            }

            var pick = new FormDialog(Owner, "Edit form fields", "Edit...");
            pick.AddNote($"This document has {fields.Count} fields. Choose one to rename, change or remove.");
            var choice = pick.AddChoice("Field", fields.Select(f => (f, $"{f.Name} ({FieldKinds.First(k => k.Value == f.Kind).Text}, page {f.PageIndex + 1})")).ToArray(), fields[0]);
            if (!await pick.ShowAsync())
            {
                return;
            }

            var field = choice();
            Viewer.GoToPage(field.PageIndex);
            var isChoice = field.Kind is FormFieldKind.Dropdown or FormFieldKind.ListBox;
            var edit = new FormDialog(Owner, "Field properties", "Apply");
            var name = edit.AddText("Name", field.Name.Contains('.', StringComparison.Ordinal) ? field.Name[(field.Name.LastIndexOf('.') + 1)..] : field.Name, hint: field.Kind == FormFieldKind.RadioButton ? "Renames the whole group of radio buttons" : null);
            var tooltip = edit.AddText("Help text", field.Tooltip);
            var choices = isChoice ? edit.AddText("Choices", string.Join('\n', field.Options), multiline: true, hint: "One choice per line") : null;
            var required = edit.AddCheck("Required", field.Required);
            var readOnly = edit.AddCheck("Read-only", field.ReadOnly);
            var remove = edit.AddCheck(field.Kind == FormFieldKind.RadioButton ? "Remove this radio button" : "Remove this field", false);
            edit.Validate = () => remove.IsChecked != true && string.IsNullOrWhiteSpace(name.Text) ? "A field needs a name." : null;
            if (!await edit.ShowAsync())
            {
                return;
            }

            if (remove.IsChecked == true)
            {
                await RunAsync("remove the field", () => Session.ReplaceAsync(bytes => PdfFormFieldWriter.RemoveAsync(bytes, Session.Password, field), Session.Password));
                return;
            }

            var change = new FormFieldChange(name.Text ?? string.Empty, tooltip.Text ?? string.Empty, required.IsChecked == true, readOnly.IsChecked == true, isChoice ? Lines(choices!.Text) : field.Options);
            await RunAsync("change the field", () => Session.ReplaceAsync(bytes => PdfFormFieldWriter.ChangeAsync(bytes, Session.Password, field, change), Session.Password));
        }

        private static IReadOnlyList<string> Lines(string? text) =>
            (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>
        /// Adds a text box where the person clicked or dragged, or a callout dragged from what it points at to where
        /// its text goes.
        /// </summary>
        private async Task AddTextBoxAsync(ToolGesture gesture, AppSettings settings, MarkupColor borderColor)
        {
            var callout = gesture.Tool == EditorTool.Callout;
            var text = await FormDialog.AskTextAsync(Owner, callout ? "Add callout" : "Add text box", "Text", multiline: true);
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var page = gesture.PageIndex;
            var info = Session.Pages[page];
            var style = new TextBoxStyle(settings.TextSize, ParseColor(settings.TextColor, MarkupColor.Black), borderColor, null);
            var author = settings.AuthorName;
            if (callout)
            {
                // The text goes beside the drag's end, on the side away from what it points at.
                var target = PageTransform.ToView(info, gesture.Start, 1.0);
                var end = PageTransform.ToView(info, gesture.End, 1.0);
                var x = target.X > end.X ? end.X - DefaultTextBoxWidth : end.X;
                var box = PageTransform.ToPdf(info, new ViewRect(x, end.Y - (DefaultTextBoxHeight / 2), DefaultTextBoxWidth, DefaultTextBoxHeight), 1.0);
                if (!await ConfirmRewriteAsync("Add callout"))
                {
                    return;
                }

                await Session.ReplaceAsync(bytes => CommentWriter().AddCalloutAsync(bytes, Session.Password, page, box, gesture.Start, text, style, author), Session.Password);
                return;
            }

            var area = gesture.PdfRect.IsEmpty
                ? PageTransform.ToPdf(info, new ViewRect(gesture.DisplayRect.X, gesture.DisplayRect.Y, DefaultTextBoxWidth, DefaultTextBoxHeight), 1.0)
                : gesture.PdfRect;
            if (!await ConfirmRewriteAsync("Add text box"))
            {
                return;
            }

            await Session.ReplaceAsync(bytes => CommentWriter().AddTextBoxAsync(bytes, Session.Password, page, area, text, style, author), Session.Password);
        }

        private async Task AddStampAsync(ToolGesture gesture, string author)
        {
            var dialog = new FormDialog(Owner, "Add stamp", "Add");
            var kinds = Enum.GetValues<StampKind>().Select(kind => (kind, CommentAppearance.StampLabel(kind))).ToArray();
            var chosen = dialog.AddChoice("Stamp", kinds, StampKind.Approved);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var kind = chosen();
            var page = gesture.PageIndex;
            var info = Session.Pages[page];
            var (width, height) = CommentAppearance.StampSize(kind);
            var area = gesture.PdfRect.IsEmpty
                ? PageTransform.ToPdf(info, new ViewRect(gesture.DisplayRect.X - (width / 2), gesture.DisplayRect.Y - (height / 2), width, height), 1.0)
                : gesture.PdfRect;
            if (!await ConfirmRewriteAsync("Add stamp"))
            {
                return;
            }

            await Session.ReplaceAsync(bytes => CommentWriter().AddStampAsync(bytes, Session.Password, page, area, kind, author), Session.Password);
        }

        private async Task AddTextAsync(ToolGesture gesture, AppSettings settings)
        {
            var text = await FormDialog.AskTextAsync(Owner, "Add text", "Text", multiline: true);
            if (text is null)
            {
                return;
            }

            var color = ParseColor(settings.TextColor, MarkupColor.Black);
            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var writer = new PdfContentWriter(Session.Document);
            await Session.ModifyAsync(
                async () =>
                {
                    for (var i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].Length > 0)
                        {
                            await writer.AddTextAsync(gesture.PageIndex, gesture.DisplayRect.X, gesture.DisplayRect.Y + (i * settings.TextSize * 1.2), lines[i], settings.TextSize, color);
                        }
                    }
                },
                DocumentChange.Content);
        }

        private async Task PlaceSignatureAsync(ToolGesture gesture)
        {
            var path = AppFolders.SignatureFile;
            if (!File.Exists(path) && !await new SignatureWindow(Owner, path, _services.Settings.AuthorName).ShowAsync())
            {
                return;
            }

            await PlaceImageFileAsync(gesture, path, 180, "Signature");
            ToolFinished?.Invoke(this, EventArgs.Empty);
        }

        private async Task PlaceImageAsync(ToolGesture gesture)
        {
            if (Owner is not { } owner || await FileDialogs.OpenFileAsync(owner, "Choose an image", FileTypes.Images) is not { } path)
            {
                return;
            }

            await PlaceImageFileAsync(gesture, path, 0, string.Empty);
            ToolFinished?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Places an image in the dragged area (keeping its shape), or at the click point at its natural size
        /// (or <paramref name="clickWidth"/> points wide), never wider than half the page. The image is a stamp
        /// annotation, selected afterward so its corner handles show and it can be moved or resized right away.
        /// </summary>
        private async Task PlaceImageFileAsync(ToolGesture gesture, string path, double clickWidth, string description)
        {
            var image = BitmapConversion.LoadFirstFrame(path);
            var info = Session.Pages[gesture.PageIndex];
            var aspect = (double)image.Height / image.Width;
            ViewRect rect;
            if (gesture.DisplayRect.Width > 4 && gesture.DisplayRect.Height > 4)
            {
                var area = gesture.DisplayRect;
                var width = Math.Min(area.Width, area.Height / aspect);
                var height = width * aspect;
                rect = new ViewRect(area.X + ((area.Width - width) / 2), area.Y + ((area.Height - height) / 2), width, height);
            }
            else
            {
                var width = clickWidth > 0 ? clickWidth : image.Width * 72.0 / 96;
                width = Math.Min(width, info.DisplayWidth / 2);
                rect = new ViewRect(gesture.DisplayRect.X, gesture.DisplayRect.Y, width, width * aspect);
            }

            var annotations = new PdfAnnotationEditor(Session.Document, _services.Clock);
            await Session.ModifyAsync(() => annotations.AddImageStampAsync(gesture.PageIndex, image, rect, _services.Settings.AuthorName, description), DocumentChange.Content);
            await RefreshAnnotationsAsync();
            Viewer.SelectAnnotation(_annotations.LastOrDefault(a => a.PageIndex == gesture.PageIndex && a.Subtype == "Stamp"));
            Viewer.Focus();
        }
    }
}
