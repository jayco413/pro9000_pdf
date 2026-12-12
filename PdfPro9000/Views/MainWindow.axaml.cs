using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PdfPro9000.Dialogs;
using PdfPro9000.Documents;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Scanning;
using PdfPro9000.Platform.Storage;
using PdfPro9000.Services;

namespace PdfPro9000.Views
{
    /// <summary>
    /// The main window: menus, toolbar, document tabs, find bar and status bar. Each tab hosts a
    /// <see cref="DocumentView"/>, which carries out the document commands.
    /// </summary>
    public partial class MainWindow : Window
    {
        private const string AppName = "PDF Pro 9000";
        private static readonly Cursor BusyCursor = new(StandardCursorType.AppStarting);
        private readonly AppServices _services;
        private readonly List<RelayCommand> _commands = new();
        private bool _closingConfirmed;
        private bool _updatingZoomBox;

        /// <summary>Creates the window with the app's shared services, for tools such as the XAML previewer that need a parameterless constructor.</summary>
        public MainWindow()
            : this(App.Services)
        {
        }

        /// <summary>Creates the window with the given services, setting up its commands, shortcuts and drag and drop.</summary>
        public MainWindow(AppServices services)
        {
            _services = services;
            CreateCommands();
            InitializeComponent();
            DataContext = this;
            AddKeyBindings();
            AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
            AddHandler(DragDrop.DragOverEvent, OnFileDragOver);
            AddHandler(DragDrop.DropEvent, OnFileDrop);
            Closing += OnClosing;
            Opened += (_, _) => FitToScreen();
            Activated += (_, _) =>
            {
                if (Current is null)
                {
                    UpdateDefaultBanner();
                }
            };
            Tabs.SelectionChanged += OnTabChanged;
            FindBox.KeyDown += OnFindKey;
            PageBox.KeyDown += OnPageBoxKey;
            PageBox.GotFocus += (_, _) => PageBox.SelectAll();
            ZoomBox.KeyDown += OnZoomKey;
            ZoomBox.SelectionChanged += OnZoomPicked;
            ZoomBox.ItemsSource = ZoomCalculator.Steps.Select(FormatZoom).ToArray();

            services.SettingsChanged += (_, _) =>
            {
                foreach (var view in Views)
                {
                    view.ApplySettings(services.Settings);
                }

                RefreshRecent();
                UpdateViewMenus();
            };
            RefreshRecent();
            UpdateViewMenus();
            UpdateChrome();
        }

        /// <summary>Picks PDFs to open, each in its own tab (Ctrl+O).</summary>
        public RelayCommand OpenCommand { get; private set; } = null!;

        /// <summary>Saves the current document to its file (Ctrl+S).</summary>
        public RelayCommand SaveCommand { get; private set; } = null!;

        /// <summary>Saves the current document to a new file (Ctrl+Shift+S).</summary>
        public RelayCommand SaveAsCommand { get; private set; } = null!;

        /// <summary>Prints the current document (Ctrl+P).</summary>
        public RelayCommand PrintCommand { get; private set; } = null!;

        /// <summary>Shows and edits the current document's properties (Ctrl+D).</summary>
        public RelayCommand PropertiesCommand { get; private set; } = null!;

        /// <summary>Closes the current tab (Ctrl+W or Ctrl+F4).</summary>
        public RelayCommand CloseTabCommand { get; private set; } = null!;

        /// <summary>Saves pages of the current document as image files.</summary>
        public RelayCommand ExportImagesCommand { get; private set; } = null!;

        /// <summary>Saves the current document's text to a plain text file.</summary>
        public RelayCommand ExportTextCommand { get; private set; } = null!;

        /// <summary>Undoes the last change (Ctrl+Z); available only when there is something to undo.</summary>
        public RelayCommand UndoCommand { get; private set; } = null!;

        /// <summary>Redoes the last undone change (Ctrl+Y or Ctrl+Shift+Z); available only when there is something to redo.</summary>
        public RelayCommand RedoCommand { get; private set; } = null!;

        /// <summary>Copies the selected text.</summary>
        public RelayCommand CopyCommand { get; private set; } = null!;

        /// <summary>Selects all the text on the current page.</summary>
        public RelayCommand SelectAllCommand { get; private set; } = null!;

        /// <summary>Shows the find bar (Ctrl+F).</summary>
        public RelayCommand FindCommand { get; private set; } = null!;

        /// <summary>Moves to the next search result (F3).</summary>
        public RelayCommand FindNextCommand { get; private set; } = null!;

        /// <summary>Moves to the previous search result (Shift+F3).</summary>
        public RelayCommand FindPreviousCommand { get; private set; } = null!;

        /// <summary>Zooms in to the next zoom step (Ctrl+Plus).</summary>
        public RelayCommand ZoomInCommand { get; private set; } = null!;

        /// <summary>Zooms out to the previous zoom step (Ctrl+Minus).</summary>
        public RelayCommand ZoomOutCommand { get; private set; } = null!;

        /// <summary>Zooms to 100% (Ctrl+1).</summary>
        public RelayCommand ActualSizeCommand { get; private set; } = null!;

        /// <summary>Zooms so the page width fills the view (Ctrl+2).</summary>
        public RelayCommand FitWidthCommand { get; private set; } = null!;

        /// <summary>Zooms so a whole page fits in the view (Ctrl+0).</summary>
        public RelayCommand FitPageCommand { get; private set; } = null!;

        /// <summary>Asks for a page number and goes there (Ctrl+G).</summary>
        public RelayCommand GoToPageCommand { get; private set; } = null!;

        /// <summary>Goes to the first page.</summary>
        public RelayCommand FirstPageCommand { get; private set; } = null!;

        /// <summary>Goes to the last page.</summary>
        public RelayCommand LastPageCommand { get; private set; } = null!;

        /// <summary>Goes to the previous page; unavailable on the first page.</summary>
        public RelayCommand PreviousPageCommand { get; private set; } = null!;

        /// <summary>Goes to the next page; unavailable on the last page.</summary>
        public RelayCommand NextPageCommand { get; private set; } = null!;

        /// <summary>Switches the organize pages grid on or off (Ctrl+Shift+O).</summary>
        public RelayCommand OrganizeCommand { get; private set; } = null!;

        /// <summary>Rotates the target pages clockwise (Ctrl+Shift+Plus).</summary>
        public RelayCommand RotateRightCommand { get; private set; } = null!;

        /// <summary>Rotates the target pages counterclockwise (Ctrl+Shift+Minus).</summary>
        public RelayCommand RotateLeftCommand { get; private set; } = null!;

        /// <summary>Inserts a blank page after the target pages.</summary>
        public RelayCommand InsertBlankCommand { get; private set; } = null!;

        /// <summary>Inserts pages from PDFs or images after the target pages.</summary>
        public RelayCommand InsertFileCommand { get; private set; } = null!;

        /// <summary>Copies chosen pages into a new document in its own tab.</summary>
        public RelayCommand ExtractCommand { get; private set; } = null!;

        /// <summary>Edits the page labels (the numbering shown for pages, such as i, ii, iii).</summary>
        public RelayCommand PageLabelsCommand { get; private set; } = null!;

        /// <summary>Makes the current document's file smaller.</summary>
        public RelayCommand ReduceSizeCommand { get; private set; } = null!;

        /// <summary>Compares the current document with another PDF and opens the marked-up result.</summary>
        public RelayCommand CompareCommand { get; private set; } = null!;

        /// <summary>Finds words, phrases and personal information and marks them for redaction.</summary>
        public RelayCommand FindRedactionsCommand { get; private set; } = null!;

        /// <summary>Removes hidden information such as metadata, scripts and attachments.</summary>
        public RelayCommand SanitizeCommand { get; private set; } = null!;

        /// <summary>Signs the current document with a digital certificate.</summary>
        public RelayCommand CertificateSignCommand { get; private set; } = null!;

        /// <summary>Finds places on the pages that look like form fields and adds fields there.</summary>
        public RelayCommand DetectFieldsCommand { get; private set; } = null!;

        /// <summary>Edits the current document's form fields.</summary>
        public RelayCommand EditFieldsCommand { get; private set; } = null!;

        /// <summary>Adds a bookmark to the current page.</summary>
        public RelayCommand AddBookmarkCommand { get; private set; } = null!;

        /// <summary>Deletes chosen pages.</summary>
        public RelayCommand DeletePagesCommand { get; private set; } = null!;

        /// <summary>Saves the current document as several smaller files.</summary>
        public RelayCommand SplitCommand { get; private set; } = null!;

        /// <summary>Adds a header or footer, such as page numbers.</summary>
        public RelayCommand HeaderFooterCommand { get; private set; } = null!;

        /// <summary>Adds a text watermark across pages.</summary>
        public RelayCommand WatermarkCommand { get; private set; } = null!;

        /// <summary>Recognizes text in scanned pages so it can be searched and copied.</summary>
        public RelayCommand OcrCommand { get; private set; } = null!;

        /// <summary>Turns comments and form fields into ordinary page content.</summary>
        public RelayCommand FlattenCommand { get; private set; } = null!;

        /// <summary>Protects the current document with a password and permissions.</summary>
        public RelayCommand ProtectCommand { get; private set; } = null!;

        /// <summary>Removes the current document's password and permission restrictions.</summary>
        public RelayCommand RemoveSecurityCommand { get; private set; } = null!;

        /// <summary>Permanently removes the content under the redaction marks.</summary>
        public RelayCommand ApplyRedactionsCommand { get; private set; } = null!;

        private long UndoBudget => Math.Max(64, _services.Configuration.UndoMemoryMegabytes) * 1024L * 1024;

        private DocumentView? Current => (Tabs.SelectedItem as TabItem)?.Content as DocumentView;

        private IEnumerable<DocumentView> Views => Tabs.Items.OfType<TabItem>().Select(t => t.Content).OfType<DocumentView>();

        /// <summary>
        /// Opens the files from the command line (or from a second launch), optionally at a page or straight to
        /// printing, and offers once to make PDF Pro 9000 the default PDF app.
        /// </summary>
        public async void HandleStartup(StartupRequest request, bool fromSecondInstance)
        {
            if (fromSecondInstance)
            {
                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }

                Activate();
            }

            foreach (var file in request.Files)
            {
                var view = await OpenFileAsync(file);
                if (view is null)
                {
                    continue;
                }

                if (request.Page is { } page)
                {
                    view.GoToPage(Math.Clamp(page - 1, 0, view.Session.Pages.Count - 1));
                }

                if (request.Print)
                {
                    await view.PrintAsync();
                }
            }

            if (!fromSecondInstance)
            {
                await OfferDefaultAppAsync();
            }
        }

        /// <summary>Maximizes the window when its default size doesn't fit the screen's working area.</summary>
        private void FitToScreen()
        {
            if (Screens.ScreenFromWindow(this) is not { } screen)
            {
                return;
            }

            var area = screen.WorkingArea;
            if (Bounds.Width * screen.Scaling > area.Width || Bounds.Height * screen.Scaling > area.Height)
            {
                WindowState = WindowState.Maximized;
            }
        }

        private static string FormatZoom(double zoom) => Math.Round(zoom * 100).ToString(CultureInfo.CurrentCulture) + "%";

        private static bool IsTyping(object? focused) => focused is TextBox or ComboBox or ComboBoxItem;

        private RelayCommand Command(Action execute, Func<bool>? canExecute = null)
        {
            var command = new RelayCommand(execute, canExecute);
            _commands.Add(command);
            return command;
        }

        private void CreateCommands()
        {
            bool HasDoc() => Current is not null;
            RelayCommand Doc(Func<DocumentView, Task> run) => Command(() => RunOnCurrent(run), HasDoc);

            OpenCommand = Command(() => _ = OpenWithDialogAsync());
            SaveCommand = Command(() => _ = SaveAsync(Current!, false), HasDoc);
            SaveAsCommand = Command(() => _ = SaveAsync(Current!, true), HasDoc);
            PrintCommand = Doc(v => v.PrintAsync());
            PropertiesCommand = Doc(v => v.ShowPropertiesAsync());
            CloseTabCommand = Command(() => _ = CloseTabAsync((TabItem)Tabs.SelectedItem!), HasDoc);
            ExportImagesCommand = Doc(v => v.ExportImagesAsync());
            ExportTextCommand = Doc(v => v.ExportTextAsync());
            UndoCommand = Command(() => RunOnCurrent(v => v.UndoAsync()), () => Current?.Session.History.CanUndo == true);
            RedoCommand = Command(() => RunOnCurrent(v => v.RedoAsync()), () => Current?.Session.History.CanRedo == true);
            CopyCommand = Doc(v => v.CopyAsync());
            SelectAllCommand = Doc(v => v.SelectAllAsync());
            FindCommand = Command(ShowFind, HasDoc);
            FindNextCommand = Command(() => _ = FindAsync(true), HasDoc);
            FindPreviousCommand = Command(() => _ = FindAsync(false), HasDoc);
            ZoomInCommand = Command(() => Current!.PageViewer.SetZoom(ZoomCalculator.ZoomIn(Current.PageViewer.Zoom)), HasDoc);
            ZoomOutCommand = Command(() => Current!.PageViewer.SetZoom(ZoomCalculator.ZoomOut(Current.PageViewer.Zoom)), HasDoc);
            ActualSizeCommand = Command(() => Current!.PageViewer.SetZoom(1.0), HasDoc);
            FitWidthCommand = Command(() => Current!.PageViewer.SetZoomMode(ZoomMode.FitWidth), HasDoc);
            FitPageCommand = Command(() => Current!.PageViewer.SetZoomMode(ZoomMode.FitPage), HasDoc);
            GoToPageCommand = Command(() => _ = AskGoToPageAsync(), HasDoc);
            FirstPageCommand = Command(() => Current!.PageViewer.GoToPage(0), HasDoc);
            LastPageCommand = Command(() => Current!.PageViewer.GoToPage(Current.Session.Pages.Count - 1), HasDoc);
            PreviousPageCommand = Command(() => Current!.PageViewer.GoToPage(Current.PageViewer.CurrentPage - 1), () => Current?.PageViewer.CurrentPage > 0);
            NextPageCommand = Command(() => Current!.PageViewer.GoToPage(Current.PageViewer.CurrentPage + 1), () => Current is { } v && v.PageViewer.CurrentPage < v.Session.Pages.Count - 1);
            OrganizeCommand = Command(() => Current!.SetOrganizing(!Current.IsOrganizing), HasDoc);
            RotateRightCommand = Command(() => RunOnCurrent(v => v.RotateAsync(1)), HasDoc);
            RotateLeftCommand = Command(() => RunOnCurrent(v => v.RotateAsync(-1)), HasDoc);
            InsertBlankCommand = Doc(v => v.InsertBlankPageAsync());
            InsertFileCommand = Doc(v => v.InsertFromFileAsync());
            ExtractCommand = Doc(v => v.ExtractPagesAsync());
            DeletePagesCommand = Doc(v => v.DeletePagesAsync());
            SplitCommand = Doc(v => v.SplitAsync());
            PageLabelsCommand = Doc(v => v.EditPageLabelsAsync());
            AddBookmarkCommand = Doc(v => v.AddBookmarkAsync());
            HeaderFooterCommand = Doc(v => v.AddHeaderFooterAsync());
            WatermarkCommand = Doc(v => v.AddWatermarkAsync());
            OcrCommand = Doc(v => v.RecognizeTextAsync());
            ReduceSizeCommand = Doc(v => v.ReduceSizeAsync());
            CompareCommand = Doc(v => v.CompareWithFileAsync());
            FlattenCommand = Doc(v => v.FlattenAsync());
            ProtectCommand = Doc(v => v.ProtectAsync());
            RemoveSecurityCommand = Doc(v => v.RemoveSecurityAsync());
            ApplyRedactionsCommand = Doc(v => v.ApplyRedactionsAsync());
            FindRedactionsCommand = Doc(v => v.FindAndMarkRedactionsAsync());
            SanitizeCommand = Doc(v => v.RemoveHiddenInformationAsync());
            CertificateSignCommand = Doc(v => v.SignWithCertificateAsync());
            DetectFieldsCommand = Doc(v => v.DetectFormFieldsAsync());
            EditFieldsCommand = Doc(v => v.EditFormFieldsAsync());
        }

        private void AddKeyBindings()
        {
            void Bind(RelayCommand command, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
                KeyBindings.Add(new KeyBinding { Command = command, Gesture = new KeyGesture(key, modifiers) });
            Bind(OpenCommand, Key.O, KeyModifiers.Control);
            Bind(SaveCommand, Key.S, KeyModifiers.Control);
            Bind(SaveAsCommand, Key.S, KeyModifiers.Control | KeyModifiers.Shift);
            Bind(PrintCommand, Key.P, KeyModifiers.Control);
            Bind(PropertiesCommand, Key.D, KeyModifiers.Control);
            Bind(CloseTabCommand, Key.W, KeyModifiers.Control);
            Bind(CloseTabCommand, Key.F4, KeyModifiers.Control);
            Bind(UndoCommand, Key.Z, KeyModifiers.Control);
            Bind(RedoCommand, Key.Y, KeyModifiers.Control);
            Bind(RedoCommand, Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
            Bind(FindCommand, Key.F, KeyModifiers.Control);
            Bind(FindNextCommand, Key.F3);
            Bind(FindPreviousCommand, Key.F3, KeyModifiers.Shift);
            Bind(ZoomInCommand, Key.OemPlus, KeyModifiers.Control);
            Bind(ZoomInCommand, Key.Add, KeyModifiers.Control);
            Bind(ZoomOutCommand, Key.OemMinus, KeyModifiers.Control);
            Bind(ZoomOutCommand, Key.Subtract, KeyModifiers.Control);
            Bind(ActualSizeCommand, Key.D1, KeyModifiers.Control);
            Bind(FitWidthCommand, Key.D2, KeyModifiers.Control);
            Bind(FitPageCommand, Key.D0, KeyModifiers.Control);
            Bind(GoToPageCommand, Key.G, KeyModifiers.Control);
            Bind(OrganizeCommand, Key.O, KeyModifiers.Control | KeyModifiers.Shift);
            Bind(RotateRightCommand, Key.OemPlus, KeyModifiers.Control | KeyModifiers.Shift);
            Bind(RotateLeftCommand, Key.OemMinus, KeyModifiers.Control | KeyModifiers.Shift);
            Bind(Command(ToggleNavigation), Key.F4);
        }

        /// <summary>
        /// Page shortcuts (V, H, Home, End, Ctrl+C, Ctrl+A) apply only when typing isn't going to a text box or a
        /// form field, where those keys edit text instead. Ctrl+Tab switches documents.
        /// </summary>
        private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Control) && Tabs.Items.Count > 1)
            {
                var step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1;
                Tabs.SelectedIndex = (Tabs.SelectedIndex + step + Tabs.Items.Count) % Tabs.Items.Count;
                e.Handled = true;
                return;
            }

            var focused = FocusManager?.GetFocusedElement();
            if (IsTyping(focused) || Current is not { } view || view.PageViewer.IsFormFieldFocused)
            {
                return;
            }

            Action? action = (e.Key, e.KeyModifiers) switch
            {
                (Key.V, KeyModifiers.None) => () => SetTool(EditorTool.Select),
                (Key.H, KeyModifiers.None) => () => SetTool(EditorTool.Hand),
                (Key.Home, KeyModifiers.None or KeyModifiers.Control) => () => view.PageViewer.GoToPage(0),
                (Key.End, KeyModifiers.None or KeyModifiers.Control) => () => view.PageViewer.GoToPage(view.Session.Pages.Count - 1),
                (Key.Escape, KeyModifiers.None) when FindBar.IsVisible => CloseFind,
                (Key.C, KeyModifiers.Control) => () => CopyCommand.Execute(null),
                (Key.A, KeyModifiers.Control) => () => SelectAllCommand.Execute(null),
                _ => null,
            };

            // Home and End in the thumbnail, bookmark and comment lists move their selection instead.
            if (action is null || (e.Key is Key.Home or Key.End && focused is ListBoxItem or ListBox or TreeViewItem or TreeView))
            {
                return;
            }

            action();
            e.Handled = true;
        }

        private async void RunOnCurrent(Func<DocumentView, Task> run)
        {
            if (Current is { } view)
            {
                await view.RunAsync("finish that", () => run(view));
                UpdateChrome();
            }
        }

        private async Task OpenWithDialogAsync()
        {
            var files = await FileDialogs.OpenFilesAsync(this, "Open", true, FileTypes.Pdf, FileTypes.All);
            await OpenFilesAsync(files);
        }

        private async Task OpenFilesAsync(IEnumerable<string> files)
        {
            foreach (var file in files)
            {
                await OpenFileAsync(file);
            }
        }

        private Task ShowWarningAsync(string message) => MessageDialog.ShowAsync(this, message, AppName, MessageButtons.Ok, MessageKind.Warning);

        /// <summary>Opens a file in a new tab, or switches to its tab if it's already open.</summary>
        private async Task<DocumentView?> OpenFileAsync(string path)
        {
            string full;
            try
            {
                full = Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                await ShowWarningAsync($"Couldn't open \"{path}\".\n\n{ex.Message}");
                return null;
            }

            var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (Views.FirstOrDefault(v => string.Equals(v.Session.FilePath, full, comparison)) is { } open)
            {
                Tabs.SelectedItem = open.Parent;
                return open;
            }

            if (SourceFileLoader.IsImage(full))
            {
                await CreateFromImagesAsync(new[] { full });
                return null;
            }

            SetStatus($"Opening {Path.GetFileName(full)}...");
            Cursor = BusyCursor;
            PdfDocumentSession? session;
            try
            {
                session = await PdfDocumentSession.OpenAsync(full, wrong => FormDialog.AskPasswordAsync(this, Path.GetFileName(full), wrong), UndoBudget);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PdfOperationException)
            {
                Cursor = null;
                SetStatus(string.Empty);
                if (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    _services.RemoveRecentFile(full);
                }

                await ShowWarningAsync($"Couldn't open \"{Path.GetFileName(full)}\".\n\n{ex.Message}");
                return null;
            }
            finally
            {
                Cursor = null;
            }

            SetStatus(string.Empty);
            if (session is null)
            {
                return null;
            }

            _services.AddRecentFile(full);
            var view = AddTab(session);
            if (_services.Settings.RestoreLastPage && _services.Settings.LastPages.TryGetValue(full, out var last) && last > 0 && last < session.Pages.Count)
            {
                view.GoToPage(last);
            }

            return view;
        }

        /// <summary>Opens a PDF made in memory (combined, extracted or created) in a new, unsaved tab.</summary>
        private async Task OpenNewDocumentAsync(SourcePdf pdf, string suggestedName)
        {
            try
            {
                var session = await PdfDocumentSession.FromBytesAsync(pdf.Bytes, null, suggestedName, _ => Task.FromResult(pdf.Password), UndoBudget);
                if (session is not null)
                {
                    AddTab(session);
                }
            }
            catch (PdfOperationException ex)
            {
                await ShowWarningAsync($"Couldn't create the document.\n\n{ex.Message}");
            }
        }

        private DocumentView AddTab(PdfDocumentSession session)
        {
            var view = new DocumentView(_services, session);
            var title = new TextBlock { Text = session.Title, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            var close = new Button { Classes = { "icon" }, Content = "", FontSize = 11, MinWidth = 24, Width = 24, Height = 24, Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0) };
            ToolTip.SetTip(close, "Close (Ctrl+W)");
            Avalonia.Automation.AutomationProperties.SetName(close, "Close tab");
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(title);
            header.Children.Add(close);
            var tab = new TabItem { Header = header, Content = view, FontSize = 14, MinHeight = 36, Padding = new Thickness(10, 2) };
            ToolTip.SetTip(tab, session.FilePath ?? session.DisplayName);
            close.Click += async (_, _) => await CloseTabAsync(tab);
            header.PointerReleased += async (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Middle)
                {
                    await CloseTabAsync(tab);
                }
            };

            void Refresh()
            {
                title.Text = session.Title;
                ToolTip.SetTip(tab, session.FilePath ?? session.DisplayName);
                if (tab.IsSelected)
                {
                    UpdateChrome();
                }
            }

            view.StatusChanged += (_, _) => Refresh();
            view.Message += (_, text) => SetStatus(text);
            view.OpenDocumentRequested += async (_, pdf) => await OpenNewDocumentAsync(pdf, Path.GetFileNameWithoutExtension(session.DisplayName) + " (extract).pdf");
            view.OpenNamedDocumentRequested += async (_, named) => await OpenNewDocumentAsync(named.Pdf, named.SuggestedName);
            view.ToolFinished += (_, _) => SetTool(EditorTool.Select);
            view.PageViewer.Tool = SelectedTool();
            Tabs.Items.Add(tab);
            Tabs.SelectedItem = tab;
            view.ApplyDefaultZoom(_services.Settings.DefaultZoomMode);
            UpdateChrome();
            return view;
        }

        /// <summary>Closes a tab, asking to save first if the document has unsaved changes.</summary>
        /// <returns>False if the person canceled.</returns>
        private async Task<bool> CloseTabAsync(TabItem tab)
        {
            if (tab.Content is not DocumentView view)
            {
                return true;
            }

            Tabs.SelectedItem = tab;
            await view.PageViewer.FlushFormAsync();
            if (view.Session.IsDirty)
            {
                var answer = await MessageDialog.ShowAsync(this, $"Save changes to \"{view.Session.DisplayName}\"?", AppName, MessageButtons.YesNoCancel, MessageKind.Question);
                if (answer == MessageResult.Cancel || (answer == MessageResult.Yes && !await SaveAsync(view, false)))
                {
                    return false;
                }
            }

            RememberPage(view);
            view.PageViewer.Detach();
            Tabs.Items.Remove(tab);
            await view.Session.DisposeAsync();
            UpdateChrome();
            return true;
        }

        private void RememberPage(DocumentView view)
        {
            if (view.Session.FilePath is { } path)
            {
                var page = view.PageViewer.CurrentPage;
                _services.UpdateSettings(s => s.LastPages[path] = page);
            }
        }

        /// <summary>Saves the document, asking for a file name for a new document or for Save as.</summary>
        /// <returns>False if the person canceled or saving failed.</returns>
        private async Task<bool> SaveAsync(DocumentView view, bool saveAs)
        {
            var path = view.Session.FilePath;
            if (saveAs || path is null)
            {
                path = await FileDialogs.SaveFileAsync(this, "Save as", view.Session.DisplayName, "pdf", path is null ? null : Path.GetDirectoryName(path), FileTypes.Pdf);
                if (path is null)
                {
                    return false;
                }
            }

            SetStatus("Saving...");
            if (!await view.SaveToAsync(path))
            {
                return false;
            }

            _services.AddRecentFile(path);
            SetStatus("Saved.");
            UpdateChrome();
            return true;
        }

        private async void OnClosing(object? sender, WindowClosingEventArgs e)
        {
            if (_closingConfirmed)
            {
                return;
            }

            e.Cancel = true;
            foreach (var tab in Tabs.Items.OfType<TabItem>().ToList())
            {
                if (!await CloseTabAsync(tab))
                {
                    return;
                }
            }

            _closingConfirmed = true;
            Close();
        }

        private void OnExit(object? sender, RoutedEventArgs e) => Close();

        private void OnTabChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!ReferenceEquals(e.Source, Tabs))
            {
                return;
            }

            if (Current is { } view)
            {
                view.PageViewer.Tool = SelectedTool();
                view.ApplySettings(_services.Settings);
            }

            UpdateChrome();
        }

        /// <summary>Updates everything that depends on the current tab: title, page box, zoom, find status and start page.</summary>
        private void UpdateChrome()
        {
            var view = Current;
            StartPage.IsVisible = view is null;
            Tabs.IsVisible = view is not null;
            PageControls.IsEnabled = view is not null;
            ZoomControls.IsEnabled = view is not null;
            foreach (var command in _commands)
            {
                command.Refresh();
            }

            if (view is null)
            {
                Title = AppName;
                PageBox.Text = string.Empty;
                PageCountText.Text = string.Empty;
                FindBar.IsVisible = false;
                ApplyRedactionsButton.IsVisible = false;
                UpdateDefaultBanner();
                return;
            }

            Title = $"{view.Session.Title} - {AppName}";
            if (!PageBox.IsKeyboardFocusWithin)
            {
                PageBox.Text = (view.PageViewer.CurrentPage + 1).ToString(CultureInfo.CurrentCulture);
            }

            PageCountText.Text = $"of {view.Session.Pages.Count}";
            _updatingZoomBox = true;
            try
            {
                if (!ZoomBox.IsKeyboardFocusWithin)
                {
                    ZoomBox.SelectedItem = null;
                    ZoomBox.Text = FormatZoom(view.PageViewer.Zoom);
                }
            }
            finally
            {
                _updatingZoomBox = false;
            }

            ApplyRedactionsButton.IsVisible = view.PageViewer.PendingRedactions.Count > 0;
            if (FindBar.IsVisible && !string.IsNullOrEmpty(FindBox.Text))
            {
                FindStatus.Text = view.SearchHitCount == 0 ? "No results" : $"{view.SearchHitNumber} of {view.SearchHitCount}";
            }
        }

        private void SetStatus(string text) => StatusText.Text = text;

        private void RefreshRecent()
        {
            var recent = _services.Settings.RecentFiles;
            RecentList.ItemsSource = recent.ToList();
            NoRecent.IsVisible = recent.Count == 0;
            RecentMenu.Items.Clear();
            foreach (var file in recent)
            {
                var item = new MenuItem { Header = file.Replace("_", "__", StringComparison.Ordinal), Tag = file };
                item.Click += OnRecentClick;
                RecentMenu.Items.Add(item);
            }

            RecentMenu.IsEnabled = recent.Count > 0;
        }

        private async void OnRecentClick(object? sender, RoutedEventArgs e)
        {
            if ((sender as Control)?.Tag is string path)
            {
                await OpenFileAsync(path);
            }
        }

        private static IReadOnlyList<string> DroppedFiles(DragEventArgs e) =>
            (e.DataTransfer.TryGetFiles() ?? Array.Empty<IStorageItem>()).Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();

        private void OnFileDragOver(object? sender, DragEventArgs e)
        {
            if (e.Handled)
            {
                return;
            }

            e.DragEffects = DroppedFiles(e).Any(SourceFileLoader.IsSupported) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private async void OnFileDrop(object? sender, DragEventArgs e)
        {
            if (e.Handled)
            {
                return;
            }

            e.Handled = true;
            var files = DroppedFiles(e);
            var images = files.Where(SourceFileLoader.IsImage).ToArray();
            await OpenFilesAsync(files.Where(f => SourceFileLoader.IsSupported(f) && !SourceFileLoader.IsImage(f)));
            if (images.Length > 0)
            {
                await CreateFromImagesAsync(images);
            }
        }

        private EditorTool SelectedTool() =>
            Toolbar.Children.OfType<ToggleButton>().FirstOrDefault(b => b.IsChecked == true)?.Tag is string tag && Enum.TryParse<EditorTool>(tag, out var tool)
                ? tool
                : EditorTool.Select;

        private void SetTool(EditorTool tool)
        {
            foreach (var button in Toolbar.Children.OfType<ToggleButton>())
            {
                button.IsChecked = (string?)button.Tag == tool.ToString();
            }

            if (Current is { } view)
            {
                view.PageViewer.Tool = tool;
                if (view.IsOrganizing)
                {
                    view.SetOrganizing(false);
                }
            }

            SetStatus(tool switch
            {
                EditorTool.Highlight or EditorTool.Underline or EditorTool.StrikeOut => "Drag across text to mark it.",
                EditorTool.Note => "Click where the note goes.",
                EditorTool.Draw => "Draw on the page.",
                EditorTool.Rectangle or EditorTool.Ellipse or EditorTool.Line or EditorTool.Arrow => "Drag on the page to draw the shape.",
                EditorTool.AddText => "Click where the text goes.",
                EditorTool.TextBox => "Click where the text box goes, or drag to size it.",
                EditorTool.Callout => "Drag from what the callout points at to where its text goes.",
                EditorTool.Cloud => "Drag around what needs attention.",
                EditorTool.Stamp => "Click where the stamp goes, or drag to size it.",
                EditorTool.Signature => "Click where your signature goes, or drag to size it.",
                EditorTool.Image => "Click where the image goes, or drag to size it.",
                EditorTool.Redact => "Drag over what should be removed, then choose Apply redactions.",
                EditorTool.FormField => "Drag a box where the field goes, or click to place one at its usual size.",
                EditorTool.EditContent => "Click text or a picture to select it. Drag to move, drag a corner to resize, double-click to change it, Delete to remove it.",
                _ => string.Empty,
            });
        }

        private void OnToolToggle(object? sender, RoutedEventArgs e)
        {
            var button = (ToggleButton)sender!;
            SetTool(button.IsChecked == true && Enum.TryParse<EditorTool>((string?)button.Tag, out var tool) ? tool : EditorTool.Select);
        }

        private void OnToolMenu(object? sender, RoutedEventArgs e)
        {
            if ((sender as MenuItem)?.Tag is string tag && Enum.TryParse<EditorTool>(tag, out var tool))
            {
                SetTool(tool);
            }
        }

        private void ShowFind()
        {
            FindBar.IsVisible = true;
            if (Current?.PageViewer.Selection is not null)
            {
                _ = FillFindFromSelectionAsync();
            }

            FindBox.Focus();
            FindBox.SelectAll();
        }

        private async Task FillFindFromSelectionAsync()
        {
            var text = await Current!.PageViewer.GetSelectedTextAsync();
            if (!string.IsNullOrWhiteSpace(text) && text.Length < 100 && !text.Contains('\n', StringComparison.Ordinal))
            {
                FindBox.Text = text.Trim();
                FindBox.SelectAll();
            }
        }

        private void CloseFind()
        {
            FindBar.IsVisible = false;
            Current?.ClearSearch();
            FindStatus.Text = string.Empty;
            Current?.PageViewer.Focus();
        }

        private void OnCloseFind(object? sender, RoutedEventArgs e) => CloseFind();

        private async Task FindAsync(bool forward)
        {
            if (Current is not { } view)
            {
                return;
            }

            if (!FindBar.IsVisible || string.IsNullOrEmpty(FindBox.Text))
            {
                ShowFind();
                return;
            }

            FindStatus.Text = "Searching...";
            await view.RunAsync("search", () => view.FindAsync(FindBox.Text, new SearchOptions(MatchCaseBox.IsChecked == true, WholeWordsBox.IsChecked == true), forward));
            UpdateChrome();
        }

        private async void OnFindKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await FindAsync(e.KeyModifiers != KeyModifiers.Shift);
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseFind();
            }
        }

        private async void OnFindOptionsChanged(object? sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(FindBox.Text))
            {
                await FindAsync(true);
            }
        }

        private void OnPageBoxKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Current is { } view)
            {
                e.Handled = true;
                if (int.TryParse(PageBox.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var page))
                {
                    view.PageViewer.GoToPage(Math.Clamp(page - 1, 0, view.Session.Pages.Count - 1));
                }

                view.PageViewer.Focus();
                UpdateChrome();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Current?.PageViewer.Focus();
                UpdateChrome();
            }
        }

        private async Task AskGoToPageAsync()
        {
            var view = Current!;
            var dialog = new FormDialog(this, "Go to page", "Go");
            var page = dialog.AddNumber($"Page (1 to {view.Session.Pages.Count})", view.PageViewer.CurrentPage + 1, 1, view.Session.Pages.Count);
            if (await dialog.ShowAsync())
            {
                view.PageViewer.GoToPage((int)page() - 1);
            }
        }

        private void OnZoomKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Current is { } view)
            {
                e.Handled = true;
                if (ZoomCalculator.TryParsePercent(ZoomBox.Text ?? string.Empty, out var zoom))
                {
                    view.PageViewer.SetZoom(ZoomCalculator.Clamp(zoom));
                }

                view.PageViewer.Focus();
                UpdateChrome();
            }
        }

        private void OnZoomPicked(object? sender, SelectionChangedEventArgs e)
        {
            if (!_updatingZoomBox && Current is { } view && ZoomBox.SelectedItem is string text && ZoomCalculator.TryParsePercent(text, out var zoom))
            {
                view.PageViewer.SetZoom(zoom);
            }
        }

        private void UpdateViewMenus()
        {
            SinglePageMenu.IsChecked = _services.Settings.PageViewMode == PageViewMode.SingleContinuous;
            TwoPageMenu.IsChecked = _services.Settings.PageViewMode == PageViewMode.TwoPageContinuous;
            NavigationMenu.IsChecked = _services.Settings.ShowNavigationPane;
        }

        private void OnSinglePageView(object? sender, RoutedEventArgs e) => _services.UpdateSettings(s => s.PageViewMode = PageViewMode.SingleContinuous);

        private void OnTwoPageView(object? sender, RoutedEventArgs e) => _services.UpdateSettings(s => s.PageViewMode = PageViewMode.TwoPageContinuous);

        private void OnToggleNavigation(object? sender, RoutedEventArgs e) => ToggleNavigation();

        private void ToggleNavigation() => _services.UpdateSettings(s => s.ShowNavigationPane = !s.ShowNavigationPane);

        private async void OnCreateFromImages(object? sender, RoutedEventArgs e)
        {
            var files = await FileDialogs.OpenFilesAsync(this, "Choose images", true, FileTypes.Images, FileTypes.All);
            if (files.Count > 0)
            {
                await CreateFromImagesAsync(files);
            }
        }

        private async Task CreateFromImagesAsync(IReadOnlyList<string> files)
        {
            try
            {
                var images = files.SelectMany(BitmapConversion.LoadImageFile).ToList();
                var bytes = await PdfDocumentBuilder.FromImagesAsync(images);
                await OpenNewDocumentAsync(new SourcePdf(bytes, null), Path.GetFileNameWithoutExtension(files[0]) + ".pdf");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException or ArgumentException or PdfOperationException)
            {
                await ShowWarningAsync($"Couldn't make a PDF from the images.\n\n{ex.Message}");
            }
        }

        private async void OnScan(object? sender, RoutedEventArgs e)
        {
            var scanner = ScannerFactory.Create();
            SetStatus("Looking for scanners...");
            IReadOnlyList<ScannerDevice> devices;
            try
            {
                devices = await scanner.ListAsync();
            }
            catch (PdfOperationException ex)
            {
                SetStatus(string.Empty);
                await ShowWarningAsync(ex.Message);
                return;
            }

            SetStatus(string.Empty);
            if (devices.Count == 0)
            {
                await MessageDialog.ShowAsync(this, "No scanner was found. Check that it is on, connected and installed, then try again.", AppName);
                return;
            }

            var dialog = new FormDialog(this, "Scan", "Scan");
            dialog.AddNote("Put the first page on the scanner. After each page you can scan another.");
            var device = dialog.AddChoice("Scanner", devices.Select(d => (d, d.Name)).ToArray(), devices[0]);
            var resolution = dialog.AddChoice("Quality", ScanSettings.Resolutions.Select(r => (r, $"{r} dpi" + (r == 200 ? " (documents)" : r == 300 ? " (small print)" : string.Empty))).ToArray(), 200);
            var mode = dialog.AddChoice("Color", new[] { (ScanColorMode.Color, "Color"), (ScanColorMode.Gray, "Gray"), (ScanColorMode.BlackAndWhite, "Black and white") }, ScanColorMode.Color);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            var settings = new ScanSettings(resolution(), mode());
            var pages = new List<PageImage>();
            while (true)
            {
                SetStatus($"Scanning page {pages.Count + 1}...");
                try
                {
                    pages.Add(await scanner.ScanAsync(device(), settings));
                }
                catch (PdfOperationException ex)
                {
                    SetStatus(string.Empty);
                    if (pages.Count == 0)
                    {
                        await ShowWarningAsync(ex.Message);
                        return;
                    }

                    if (await MessageDialog.ShowAsync(this, $"{ex.Message}\n\nMake a PDF from the {pages.Count} page(s) already scanned?", AppName, MessageButtons.YesNo, MessageKind.Warning) != MessageResult.Yes)
                    {
                        return;
                    }

                    break;
                }

                SetStatus(string.Empty);
                var next = await MessageDialog.ShowAsync(this, $"{pages.Count} page(s) scanned. Put the next page on the scanner and choose Yes to scan it, or No to finish.", "Scan another page?", MessageButtons.YesNoCancel);
                if (next == MessageResult.Cancel)
                {
                    return;
                }

                if (next == MessageResult.No)
                {
                    break;
                }
            }

            try
            {
                var bytes = await PdfDocumentBuilder.FromImagesAsync(pages);
                await OpenNewDocumentAsync(new SourcePdf(bytes, null), $"Scan {_services.Clock.Now.LocalDateTime:yyyy-MM-dd HHmm}.pdf");
            }
            catch (PdfOperationException ex)
            {
                await ShowWarningAsync($"Couldn't make a PDF from the scan.\n\n{ex.Message}");
            }
        }

        private async void OnCreateFromClipboard(object? sender, RoutedEventArgs e)
        {
            var bitmap = Clipboard is { } clipboard ? await clipboard.TryGetBitmapAsync() : null;
            if (bitmap is null)
            {
                await MessageDialog.ShowAsync(this, "The clipboard has no image. Copy a screenshot or picture first.", AppName);
                return;
            }

            try
            {
                using (bitmap)
                {
                    var page = new PageImage(BitmapConversion.FromBitmap(bitmap), 96, 96);
                    var bytes = await PdfDocumentBuilder.FromImagesAsync(new[] { page });
                    await OpenNewDocumentAsync(new SourcePdf(bytes, null), "Clipboard.pdf");
                }
            }
            catch (PdfOperationException ex)
            {
                await ShowWarningAsync($"Couldn't make a PDF from the image.\n\n{ex.Message}");
            }
        }

        private async void OnCreateBlank(object? sender, RoutedEventArgs e)
        {
            var dialog = new FormDialog(this, "Create blank PDF", "Create");
            var size = dialog.AddChoice("Page size", new[] { ((612.0, 792.0), "Letter (8.5 × 11 in)"), ((612.0, 1008.0), "Legal (8.5 × 14 in)"), ((595.0, 842.0), "A4") }, (612.0, 792.0));
            var count = dialog.AddNumber("Number of pages", 1, 1, 500);
            if (!await dialog.ShowAsync())
            {
                return;
            }

            try
            {
                var (width, height) = size();
                var bytes = await PdfDocumentBuilder.BlankAsync((int)count(), width, height);
                await OpenNewDocumentAsync(new SourcePdf(bytes, null), "Untitled.pdf");
            }
            catch (PdfOperationException ex)
            {
                await ShowWarningAsync($"Couldn't create the PDF.\n\n{ex.Message}");
            }
        }

        private async void OnCombine(object? sender, RoutedEventArgs e)
        {
            var window = new CombineWindow(this, Current?.Session.FilePath is { } path ? new[] { path } : Array.Empty<string>());
            if (!await window.ShowAsync())
            {
                return;
            }

            try
            {
                SetStatus("Combining...");
                var sources = new List<(byte[] Bytes, string? Password)>();
                foreach (var file in window.Files)
                {
                    // A file open here with unsaved changes is combined as it is now, not as last saved.
                    var open = Views.FirstOrDefault(v => v.Session.IsDirty && v.Session.FilePath is { } p
                        && string.Equals(Path.GetFullPath(p), Path.GetFullPath(file), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
                    if (open is not null)
                    {
                        sources.Add((await open.Session.GetBytesAsync(), open.Session.Password));
                        continue;
                    }

                    var source = await SourceFileLoader.LoadAsync(file, wrong => FormDialog.AskPasswordAsync(this, Path.GetFileName(file), wrong));
                    if (source is not null)
                    {
                        sources.Add((source.Bytes, source.Password));
                    }
                }

                if (sources.Count > 0)
                {
                    var bytes = await PdfDocumentBuilder.MergeAsync(sources);
                    await OpenNewDocumentAsync(new SourcePdf(bytes, null), "Combined.pdf");
                }

                SetStatus(string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException or ArgumentException or PdfOperationException)
            {
                SetStatus(string.Empty);
                await ShowWarningAsync($"Couldn't combine the files.\n\n{ex.Message}");
            }
        }

        private async void OnChangeSignature(object? sender, RoutedEventArgs e)
        {
            if (await new SignatureWindow(this, AppFolders.SignatureFile, _services.Settings.AuthorName).ShowAsync())
            {
                SetStatus("Signature saved. Choose Sign and click where it goes.");
            }
        }

        private async void OnSettings(object? sender, RoutedEventArgs e)
        {
            var settings = _services.Settings;
            var dialog = new FormDialog(this, "Settings", "Save");
            var theme = dialog.AddChoice("Theme", new[] { (AppTheme.System, "Use the system setting"), (AppTheme.Light, "Light"), (AppTheme.Dark, "Dark") }, settings.Theme);
            var zoom = dialog.AddChoice("Zoom when opening a document", new[] { (ZoomMode.FitWidth, "Fit width"), (ZoomMode.FitPage, "Fit page"), (ZoomMode.Custom, "Actual size") }, settings.DefaultZoomMode);
            var restore = dialog.AddCheck("Reopen documents at the page I left off", settings.RestoreLastPage);
            var author = dialog.AddText("Author name for comments", settings.AuthorName);
            var colors = new[] { ("#FFEB3B", "Yellow"), ("#66BB6A", "Green"), ("#4FC3F7", "Blue"), ("#F48FB1", "Pink"), ("#FFA726", "Orange") };
            var highlight = AddColorChoice(dialog, "Highlight color", colors, settings.HighlightColor);
            var inks = new[] { ("#1E88E5", "Blue"), ("#000000", "Black"), ("#E53935", "Red"), ("#43A047", "Green") };
            var ink = AddColorChoice(dialog, "Drawing color", inks, settings.InkColor);
            var shape = AddColorChoice(dialog, "Shape and line color", inks, settings.ShapeColor, fallback: 2);
            var texts = new[] { ("#000000", "Black"), ("#1E88E5", "Blue"), ("#E53935", "Red"), ("#43A047", "Green") };
            var textColor = AddColorChoice(dialog, "Added text color", texts, settings.TextColor);
            var textSize = dialog.AddNumber("Added text size (points)", settings.TextSize, 4, 96);
            if (DefaultAppRegistration.IsRegistered())
            {
                dialog.AddNote(DefaultAppRegistration.IsDefault()
                    ? "PDF Pro 9000 opens your PDF files."
                    : "Another app opens your PDF files. Use Help > Make PDF Pro 9000 the default PDF app to change that.");
            }

            if (!await dialog.ShowAsync())
            {
                return;
            }

            _services.UpdateSettings(s =>
            {
                s.Theme = theme();
                s.DefaultZoomMode = zoom();
                s.RestoreLastPage = restore.IsChecked == true;
                s.AuthorName = string.IsNullOrWhiteSpace(author.Text) ? Environment.UserName : author.Text.Trim();
                s.HighlightColor = highlight();
                s.InkColor = ink();
                s.ShapeColor = shape();
                s.TextColor = textColor();
                s.TextSize = textSize();
            });
        }

        /// <summary>
        /// Adds a color choice for a setting. A saved color that isn't one of the options (set in the settings file, or
        /// spelled in lowercase) is offered as "Current color", so saving other settings doesn't change it.
        /// </summary>
        /// <param name="dialog">The Settings dialog.</param>
        /// <param name="label">The choice's label.</param>
        /// <param name="options">The listed colors, as <c>#RRGGBB</c>.</param>
        /// <param name="saved">The color saved in the settings.</param>
        /// <param name="fallback">The option to select when the saved color can't be read.</param>
        private static Func<string> AddColorChoice(FormDialog dialog, string label, IReadOnlyList<(string Hex, string Text)> options, string saved, int fallback = 0)
        {
            if (!MarkupColor.TryParse(saved, out var current))
            {
                return dialog.AddChoice(label, options, options[fallback].Hex);
            }

            var match = options.FirstOrDefault(o => MarkupColor.TryParse(o.Hex, out var color) && color == current);
            return match.Hex is not null
                ? dialog.AddChoice(label, options, match.Hex)
                : dialog.AddChoice(label, options.Prepend((saved, "Current color")).ToList(), saved);
        }

        /// <summary>Asks once, on the first launch after install, whether to open PDFs with PDF Pro 9000 (Windows only).</summary>
        private async Task OfferDefaultAppAsync()
        {
            UpdateDefaultBanner();
            if (_services.Settings.DefaultAppOffered || !DefaultAppRegistration.IsRegistered() || DefaultAppRegistration.IsDefault())
            {
                return;
            }

            _services.UpdateSettings(s => s.DefaultAppOffered = true);
            var answer = await MessageDialog.ShowAsync(
                this,
                "Open PDF files with PDF Pro 9000?\n\nWindows asks you to confirm this yourself: Settings opens at PDF Pro 9000, where you click Set default.",
                AppName,
                MessageButtons.YesNo,
                MessageKind.Question);
            if (answer == MessageResult.Yes)
            {
                await OpenDefaultAppsSettingsAsync();
            }
        }

        private void UpdateDefaultBanner()
        {
            var registered = DefaultAppRegistration.IsRegistered();
            DefaultAppBanner.IsVisible = registered && !DefaultAppRegistration.IsDefault();
            DefaultAppMenu.IsVisible = registered;
        }

        private async void OnMakeDefault(object? sender, RoutedEventArgs e) => await OpenDefaultAppsSettingsAsync();

        private async Task OpenDefaultAppsSettingsAsync()
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            try
            {
                DefaultAppRegistration.OpenDefaultAppsSettings();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                await ShowWarningAsync($"Couldn't open Settings.\n\n{ex.Message}");
            }
        }

        private async void OnFeedback(object? sender, RoutedEventArgs e)
        {
            var url = _services.Configuration.FeedbackUrl;
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }

        private async void OnAbout(object? sender, RoutedEventArgs e)
        {
            var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
            await MessageDialog.ShowAsync(
                this,
                $"{AppName} {version}\n\n"
                + $"{AppName} is free software under the MIT License.\n\n"
                + "PDF rendering by PDFium (BSD and Apache License 2.0). PDF security and metadata by PDFsharp (MIT License). "
                + "Text recognition by Tesseract (Apache License 2.0) and Leptonica (BSD License). "
                + "User interface by Avalonia (MIT License), with SkiaSharp, HarfBuzz and ANGLE (MIT and BSD licenses), "
                + "on the .NET runtime (MIT License). Text font Inter, signature font Dancing Script (SIL OFL 1.1). "
                + "Icons by Font Awesome Free (CC BY 4.0, font SIL OFL 1.1). TIFF reading by LibTiff.NET (BSD License).\n\n"
                + "The full license texts and notices are in THIRD-PARTY-NOTICES.txt in the licenses folder where "
                + $"{AppName} is installed.",
                $"About {AppName}");
        }
    }
}
