using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// A small modal dialog built from labeled fields, used for the app's many simple prompts (passwords, page
    /// ranges, header and footer, watermark and so on). Fields validate when OK is pressed.
    /// </summary>
    public sealed class FormDialog : Window
    {
        private const double FieldWidth = 520;
        private readonly Window? _owner;
        private readonly StackPanel _fields = new();
        private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), IsVisible = false, MaxWidth = FieldWidth };
        private readonly List<Func<string?>> _validators = new();
        private Control? _firstInput;

        /// <summary>Creates an empty form; add fields with the Add methods before showing it.</summary>
        /// <param name="owner">The window to show over, or null during startup.</param>
        /// <param name="title">The window title.</param>
        /// <param name="okText">The caption of the confirming button, such as "Open".</param>
        public FormDialog(Window? owner, string title, string okText = "OK")
        {
            _owner = owner;
            Title = title;
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            MinWidth = 420;
            _error[!TextBlock.ForegroundProperty] = this.GetResourceObservable("ErrorTextBrush").ToBinding();

            var ok = new Button { Content = okText, IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            ok.Click += (_, _) => Accept();
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            cancel.Click += (_, _) => DialogHost.Close(this, false);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);

            var root = new StackPanel { Margin = new Thickness(20) };
            root.Children.Add(_fields);
            root.Children.Add(_error);
            root.Children.Add(buttons);
            Content = new ScrollViewer { Content = root, MaxHeight = 760, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Tag = false;
            Opened += (_, _) => _firstInput?.Focus();
        }

        /// <summary>Extra check run after the field checks; returns an error message or null.</summary>
        public Func<string?>? Validate { get; set; }

        /// <summary>Shows the dialog; true when the person pressed OK and every field was valid.</summary>
        public Task<bool> ShowAsync() => DialogHost.ShowAsync(this, _owner, false);

        /// <summary>Asks for a document password. Returns null when canceled.</summary>
        public static async Task<string?> AskPasswordAsync(Window? owner, string fileName, bool wrongPassword)
        {
            var dialog = new FormDialog(owner, "Password required", "Open");
            dialog.AddNote(wrongPassword
                ? $"That password didn't open \"{fileName}\". Try again."
                : $"\"{fileName}\" is protected. Enter the password to open it.");
            var password = dialog.AddPassword("Password");
            return await dialog.ShowAsync() ? password.Text ?? string.Empty : null;
        }

        /// <summary>Asks for one line (or several) of text. Returns null when canceled.</summary>
        public static async Task<string?> AskTextAsync(Window? owner, string title, string label, string value = "", bool multiline = false, bool allowEmpty = false)
        {
            var dialog = new FormDialog(owner, title);
            var box = dialog.AddText(label, value, multiline);
            if (!allowEmpty)
            {
                dialog.Validate = () => string.IsNullOrWhiteSpace(box.Text) ? "Enter some text." : null;
            }

            return await dialog.ShowAsync() ? box.Text ?? string.Empty : null;
        }

        /// <summary>Asks for a set of pages. Returns null when canceled.</summary>
        public static async Task<IReadOnlyList<int>?> AskPagesAsync(Window? owner, string title, int pageCount, string initial, string okText = "OK")
        {
            var dialog = new FormDialog(owner, title, okText);
            var pages = dialog.AddPageRange("Pages", pageCount, initial);
            return await dialog.ShowAsync() ? pages() : null;
        }

        /// <summary>Adds a paragraph of explanation that the person can select and copy.</summary>
        public void AddNote(string text)
        {
            _fields.Children.Add(new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12), MaxWidth = FieldWidth });
        }

        /// <summary>Adds a labeled text box; read the entry from its <see cref="TextBox.Text"/>.</summary>
        /// <param name="multiline">True for a taller box that wraps and accepts Enter.</param>
        /// <param name="hint">Smaller text shown under the box, or null for none.</param>
        /// <param name="label">The label shown beside the box.</param>
        /// <param name="value">The text the box starts with.</param>
        public TextBox AddText(string label, string value = "", bool multiline = false, string? hint = null)
        {
            var box = new TextBox
            {
                Text = value,
                AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = multiline ? 90 : 0,
                Width = FieldWidth,
            };
            AddField(label, box, hint);
            return box;
        }

        /// <summary>Adds a masked text box; read the password from its <see cref="TextBox.Text"/>.</summary>
        public TextBox AddPassword(string label)
        {
            var box = new TextBox { PasswordChar = '•', Width = FieldWidth };
            AddField(label, box, null);
            return box;
        }

        /// <summary>Adds a number field checked against a range; read the value with the returned function.</summary>
        public Func<double> AddNumber(string label, double value, double min, double max, string? hint = null)
        {
            var box = new TextBox { Text = value.ToString(CultureInfo.CurrentCulture), Width = 160, HorizontalAlignment = HorizontalAlignment.Left };
            AddField(label, box, hint);
            _validators.Add(() => double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var v) && v >= min && v <= max
                ? null
                : $"{label} must be a number from {min.ToString(CultureInfo.CurrentCulture)} to {max.ToString(CultureInfo.CurrentCulture)}.");
            return () => double.Parse(box.Text ?? string.Empty, NumberStyles.Float, CultureInfo.CurrentCulture);
        }

        /// <summary>Adds a page range field ("1-3, 5", "all", "odd"); read the zero-based pages with the returned function.</summary>
        public Func<IReadOnlyList<int>> AddPageRange(string label, int pageCount, string initial = "all")
        {
            var box = AddText(label, initial, hint: $"For example 1-3, 5, 8- or all. This document has {pageCount} page{(pageCount == 1 ? string.Empty : "s")}.");
            _validators.Add(() => PageRangeParser.TryParse(box.Text ?? string.Empty, pageCount, out _, out var error) ? null : error);
            return () =>
            {
                PageRangeParser.TryParse(box.Text ?? string.Empty, pageCount, out var pages, out _);
                return pages;
            };
        }

        /// <summary>Adds a drop-down list; read the chosen value with the returned function.</summary>
        public Func<T> AddChoice<T>(string label, IReadOnlyList<(T Value, string Text)> options, T selected)
        {
            var combo = new ComboBox { Width = FieldWidth };
            foreach (var option in options)
            {
                combo.Items.Add(new ComboBoxItem { Content = option.Text, Tag = option.Value });
                if (EqualityComparer<T>.Default.Equals(option.Value, selected))
                {
                    combo.SelectedIndex = combo.Items.Count - 1;
                }
            }

            if (combo.SelectedIndex < 0)
            {
                combo.SelectedIndex = 0;
            }

            AddField(label, combo, null);
            return () => (T)((ComboBoxItem)combo.SelectedItem!).Tag!;
        }

        /// <summary>Adds a check box; read the choice from its <see cref="ToggleButton.IsChecked"/>.</summary>
        public CheckBox AddCheck(string text, bool value)
        {
            var box = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 0, 0, 8) };
            _fields.Children.Add(box);
            return box;
        }

        private void AddField(string label, Control input, string? hint)
        {
            _firstInput ??= input;
            var caption = new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4) };
            _fields.Children.Add(caption);

            // Screen readers (and UI tests) find the field by its label.
            AutomationProperties.SetName(input, label);
            AutomationProperties.SetLabeledBy(input, caption);
            _fields.Children.Add(input);
            if (hint is not null)
            {
                _fields.Children.Add(new TextBlock { Text = hint, Opacity = 0.75, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), MaxWidth = FieldWidth });
            }

            _fields.Children.Add(new Border { Height = 12 });
        }

        private void Accept()
        {
            var error = _validators.Select(v => v()).FirstOrDefault(m => m is not null) ?? Validate?.Invoke();
            if (error is not null)
            {
                _error.Text = error;
                _error.IsVisible = true;
                return;
            }

            DialogHost.Close(this, true);
        }
    }
}
