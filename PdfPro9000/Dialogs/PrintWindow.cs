using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Services.Printing;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// Chooses the printer, pages, copies, page scaling, pages per sheet or booklet, two-sided printing and grayscale.
    /// </summary>
    public sealed class PrintWindow : Window
    {
        private const int MaxCopies = 999;
        private readonly Window? _owner;
        private readonly ComboBox _printer = new() { MinWidth = 360 };
        private readonly RadioButton _all = new() { Content = "All pages", IsChecked = true, GroupName = "pages" };
        private readonly RadioButton _current;
        private readonly RadioButton _range = new() { Content = "Pages", GroupName = "pages" };
        private readonly TextBox _rangeText = new() { Width = 200, Margin = new Thickness(8, 0, 0, 0) };
        private readonly NumericUpDown _copies = new() { Minimum = 1, Maximum = MaxCopies, Value = 1, Increment = 1, FormatString = "0", Width = 140, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly ComboBox _scaling = new() { MinWidth = 240 };
        private readonly NumericUpDown _percent = new() { Minimum = PrintOptions.MinPercent, Maximum = PrintOptions.MaxPercent, Value = 100, Increment = 5, FormatString = "0", Width = 140, Margin = new Thickness(8, 0, 0, 0) };
        private readonly ComboBox _perSheet = new() { MinWidth = 120 };
        private readonly CheckBox _booklet = new() { Content = "Booklet (fold sheets in half)" };
        private readonly ComboBox _duplex = new() { MinWidth = 240 };
        private readonly CheckBox _grayscale = new() { Content = "Print in grayscale" };
        private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
        private readonly int _pageCount;
        private readonly int _currentPage;

        /// <summary>Creates the dialog for a document, starting with all pages and the default printer selected.</summary>
        /// <param name="owner">The window to show over, or null during startup.</param>
        /// <param name="printers">The installed printers and the system default.</param>
        /// <param name="pageCount">The number of pages in the document.</param>
        /// <param name="currentPage">The zero-based page in view, offered as the Current page choice.</param>
        public PrintWindow(Window? owner, PrinterList printers, int pageCount, int currentPage)
        {
            _owner = owner;
            _pageCount = pageCount;
            _currentPage = currentPage;
            Title = "Print";
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            _error[!TextBlock.ForegroundProperty] = this.GetResourceObservable("ErrorTextBrush").ToBinding();
            _current = new RadioButton { Content = $"Current page ({currentPage + 1})", GroupName = "pages" };
            _rangeText.Text = $"1-{pageCount}";
            _rangeText.GotFocus += (_, _) => _range.IsChecked = true;

            foreach (var name in printers.Printers)
            {
                _printer.Items.Add(name);
            }

            _printer.SelectedItem = printers.Default is { } preferred && printers.Printers.Contains(preferred) ? preferred : printers.Printers.FirstOrDefault();

            _scaling.Items.Add("Fit to printable area");
            _scaling.Items.Add("Actual size");
            _scaling.Items.Add("Shrink oversized pages");
            _scaling.Items.Add("Custom scale");
            _scaling.SelectedIndex = 0;
            _scaling.SelectionChanged += (_, _) => UpdateEnabled();
            foreach (var count in PrintOptions.SupportedPagesPerSheet)
            {
                _perSheet.Items.Add(count.ToString(System.Globalization.CultureInfo.CurrentCulture));
            }

            _perSheet.SelectedIndex = 0;
            _perSheet.SelectionChanged += (_, _) => UpdateEnabled();
            _duplex.Items.Add("One-sided");
            _duplex.Items.Add("Two-sided, flip on long edge");
            _duplex.Items.Add("Two-sided, flip on short edge");
            _duplex.SelectedIndex = 0;
            _booklet.IsCheckedChanged += (_, _) =>
            {
                // Booklets are printed on both sides and turned on the short edge so the folded pages read in order.
                if (_booklet.IsChecked == true)
                {
                    _duplex.SelectedIndex = (int)DuplexMode.ShortEdge;
                }

                UpdateEnabled();
            };

            Label(_printer, "Printer");
            Label(_rangeText, "Page range");
            Label(_copies, "Copies");
            Label(_scaling, "Page scaling");
            Label(_percent, "Custom scale percent");
            Label(_perSheet, "Pages per sheet");
            Label(_duplex, "Two-sided printing");
            UpdateEnabled();

            var rangeRow = new StackPanel { Orientation = Orientation.Horizontal };
            rangeRow.Children.Add(_range);
            rangeRow.Children.Add(_rangeText);

            var print = new Button { Content = "Print", IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            print.Click += (_, _) => Accept();
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            cancel.Click += (_, _) => DialogHost.Close<PrintRequest?>(this, null);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(print);
            buttons.Children.Add(cancel);

            var root = new StackPanel { Margin = new Thickness(20), Spacing = 6 };
            root.Children.Add(new TextBlock { Text = "Printer" });
            root.Children.Add(_printer);
            root.Children.Add(new TextBlock { Text = "Pages", Margin = new Thickness(0, 10, 0, 0) });
            root.Children.Add(_all);
            root.Children.Add(_current);
            root.Children.Add(rangeRow);
            root.Children.Add(new TextBlock { Text = "Copies", Margin = new Thickness(0, 10, 0, 0) });
            root.Children.Add(_copies);
            root.Children.Add(new TextBlock { Text = "Page scaling", Margin = new Thickness(0, 10, 0, 0) });
            var scalingRow = new StackPanel { Orientation = Orientation.Horizontal };
            scalingRow.Children.Add(_scaling);
            scalingRow.Children.Add(_percent);
            scalingRow.Children.Add(new TextBlock { Text = "%", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) });
            root.Children.Add(scalingRow);
            root.Children.Add(new TextBlock { Text = "Pages per sheet", Margin = new Thickness(0, 10, 0, 0) });
            root.Children.Add(_perSheet);
            root.Children.Add(_booklet);
            root.Children.Add(new TextBlock { Text = "Sides", Margin = new Thickness(0, 10, 0, 0) });
            root.Children.Add(_duplex);
            root.Children.Add(_grayscale);
            root.Children.Add(_error);
            root.Children.Add(buttons);
            Content = root;
        }

        /// <summary>Shows the window; returns what to print, or null when canceled.</summary>
        public Task<PrintRequest?> ShowAsync() => DialogHost.ShowAsync<PrintRequest?>(this, _owner, null);

        private void Accept()
        {
            if (_printer.SelectedItem is not string printer)
            {
                ShowError("Choose a printer.");
                return;
            }

            IReadOnlyList<int> pages;
            if (_current.IsChecked == true)
            {
                pages = new[] { _currentPage };
            }
            else if (_range.IsChecked == true)
            {
                if (!PageRangeParser.TryParse(_rangeText.Text, _pageCount, out pages, out var error))
                {
                    ShowError(error);
                    return;
                }
            }
            else
            {
                pages = Enumerable.Range(0, _pageCount).ToArray();
            }

            var copies = (int)Math.Clamp(_copies.Value ?? 1, 1, MaxCopies);
            DialogHost.Close<PrintRequest?>(this, new PrintRequest(printer, pages, copies, ReadOptions()));
        }

        private PrintOptions ReadOptions() => new(
            Scaling: (PrintScaling)Math.Max(0, _scaling.SelectedIndex),
            CustomPercent: (int)Math.Clamp(_percent.Value ?? 100, PrintOptions.MinPercent, PrintOptions.MaxPercent),
            PagesPerSheet: PrintOptions.SupportedPagesPerSheet[Math.Max(0, _perSheet.SelectedIndex)],
            Booklet: _booklet.IsChecked == true,
            Duplex: (DuplexMode)Math.Max(0, _duplex.SelectedIndex),
            Grayscale: _grayscale.IsChecked == true);

        /// <summary>
        /// Scaling only applies to one page per sheet, the custom percentage only to custom scaling, and a booklet
        /// sets its own layout.
        /// </summary>
        private void UpdateEnabled()
        {
            var booklet = _booklet.IsChecked == true;
            _perSheet.IsEnabled = !booklet;
            _scaling.IsEnabled = !booklet && _perSheet.SelectedIndex <= 0;
            _percent.IsEnabled = _scaling.IsEnabled && _scaling.SelectedIndex == (int)PrintScaling.Custom;
            _duplex.IsEnabled = !booklet;
        }

        private static void Label(Control control, string name) => AutomationProperties.SetName(control, name);

        private void ShowError(string text)
        {
            _error.Text = text;
            _error.IsVisible = true;
        }
    }
}
