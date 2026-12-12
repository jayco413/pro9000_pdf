using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// A small message box: an icon, the message and a row of buttons. Enter chooses the first button and Escape the
    /// cancel button.
    /// </summary>
    public sealed class MessageDialog : Window
    {
        private const string InfoGlyph = "";
        private const string QuestionGlyph = "";
        private const string WarningGlyph = "";
        private const string ErrorGlyph = "";

        private readonly MessageResult _cancelResult;

        private MessageDialog(string message, string title, MessageButtons buttons, MessageKind kind)
        {
            Title = title;
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            MinWidth = 360;
            MaxWidth = 560;

            var choices = buttons switch
            {
                MessageButtons.OkCancel => new[] { (MessageResult.Ok, "OK"), (MessageResult.Cancel, "Cancel") },
                MessageButtons.YesNo => new[] { (MessageResult.Yes, "Yes"), (MessageResult.No, "No") },
                MessageButtons.YesNoCancel => new[] { (MessageResult.Yes, "Yes"), (MessageResult.No, "No"), (MessageResult.Cancel, "Cancel") },
                _ => new[] { (MessageResult.Ok, "OK") },
            };
            _cancelResult = choices.Any(c => c.Item1 == MessageResult.Cancel)
                ? MessageResult.Cancel
                : choices.Any(c => c.Item1 == MessageResult.No) ? MessageResult.No : MessageResult.Ok;
            Tag = _cancelResult;

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 20, 0, 0) };
            foreach (var (result, text) in choices)
            {
                var button = new Button { Content = text, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = row.Children.Count == 0, IsCancel = result == _cancelResult };
                button.Click += (_, _) => DialogHost.Close(this, result);
                row.Children.Add(button);
            }

            var (glyph, color) = kind switch
            {
                MessageKind.Question => (QuestionGlyph, Color.FromRgb(0x1E, 0x88, 0xE5)),
                MessageKind.Warning => (WarningGlyph, Color.FromRgb(0xF5, 0x9E, 0x0B)),
                MessageKind.Error => (ErrorGlyph, Color.FromRgb(0xE5, 0x39, 0x35)),
                _ => (InfoGlyph, Color.FromRgb(0x1E, 0x88, 0xE5)),
            };
            var icon = new TextBlock
            {
                Text = glyph,
                FontSize = 28,
                Foreground = new SolidColorBrush(color),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 16, 0),
            };
            if (Application.Current?.TryFindResource("IconFont", out var font) == true && font is FontFamily family)
            {
                icon.FontFamily = family;
            }

            var body = new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 460, VerticalAlignment = VerticalAlignment.Center };
            var top = new DockPanel();
            DockPanel.SetDock(icon, Dock.Left);
            top.Children.Add(icon);
            top.Children.Add(body);

            var root = new StackPanel { Margin = new Thickness(24, 20) };
            root.Children.Add(top);
            root.Children.Add(row);
            Content = root;
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    DialogHost.Close(this, _cancelResult);
                }
            };
        }

        /// <summary>Shows a message and waits for the person to choose a button.</summary>
        /// <param name="owner">The window to show over, or null during startup.</param>
        /// <returns>The chosen button; Escape or closing the window counts as Cancel, or No when there is no Cancel.</returns>
        /// <param name="message">The text to show; blank lines separate paragraphs.</param>
        /// <param name="title">The window title.</param>
        /// <param name="buttons">Which buttons to offer.</param>
        /// <param name="kind">The icon, which says how serious the message is.</param>
        public static Task<MessageResult> ShowAsync(Window? owner, string message, string title, MessageButtons buttons = MessageButtons.Ok, MessageKind kind = MessageKind.Information)
        {
            var dialog = new MessageDialog(message, title, buttons, kind);
            return DialogHost.ShowAsync(dialog, owner, dialog._cancelResult);
        }
    }
}
