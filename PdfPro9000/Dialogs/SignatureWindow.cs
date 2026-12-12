using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// Lets the person draw a signature, or type one in a handwriting-style font, and saves it as a transparent PNG
    /// to reuse with the Sign tool.
    /// </summary>
    public sealed class SignatureWindow : Window
    {
        private const double PadWidth = 520;
        private const double PadHeight = 180;
        private const double TypedFontSize = 52;
        private const double SaveScale = 3;
        private const double CropMargin = 4;

        private readonly Window? _owner;
        private readonly SignaturePad _pad = new() { Width = PadWidth, Height = PadHeight };
        private readonly TextBox _typed;
        private readonly TabControl _tabs;
        private readonly string _savePath;
        private readonly FontFamily _signatureFont;

        /// <summary>Creates the window with the Draw and Type choices.</summary>
        /// <param name="owner">The window to show over, or null during startup.</param>
        /// <param name="savePath">Where the signature PNG is written when the person saves it.</param>
        /// <param name="suggestedName">The name to fill in for a typed signature, such as the author name from the settings.</param>
        public SignatureWindow(Window? owner, string savePath, string suggestedName)
        {
            _owner = owner;
            _savePath = savePath;
            Title = "Create signature";
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            Tag = false;
            _signatureFont = Application.Current?.TryFindResource("SignatureFont", out var font) == true && font is FontFamily family ? family : FontFamily.Default;

            var clear = new Button { Content = "Clear", MinWidth = 80, Margin = new Thickness(0, 8, 0, 0) };
            clear.Click += (_, _) => _pad.Clear();
            var drawPanel = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            drawPanel.Children.Add(new TextBlock { Text = "Sign in the box with your mouse, pen or finger.", Margin = new Thickness(0, 0, 0, 8) });
            drawPanel.Children.Add(new Border { BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Child = _pad, HorizontalAlignment = HorizontalAlignment.Left });
            drawPanel.Children.Add(clear);

            _typed = new TextBox { Text = suggestedName, FontSize = 16, Margin = new Thickness(0, 0, 0, 12), Width = PadWidth, HorizontalAlignment = HorizontalAlignment.Left };
            Avalonia.Automation.AutomationProperties.SetName(_typed, "Your name");
            Avalonia.Automation.AutomationProperties.SetName(_pad, "Signature pad");
            var preview = new TextBlock
            {
                FontFamily = _signatureFont,
                FontSize = TypedFontSize,
                Foreground = new SolidColorBrush(SignaturePad.InkColor),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0),
                Text = suggestedName,
            };
            _typed.TextChanged += (_, _) => preview.Text = _typed.Text;
            var typePanel = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            typePanel.Children.Add(new TextBlock { Text = "Type your name.", Margin = new Thickness(0, 0, 0, 8) });
            typePanel.Children.Add(_typed);
            typePanel.Children.Add(new Border { Width = PadWidth, Height = PadHeight, Background = Brushes.White, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Child = preview, HorizontalAlignment = HorizontalAlignment.Left });

            _tabs = new TabControl();
            _tabs.Items.Add(new TabItem { Header = "Draw", Content = drawPanel });
            _tabs.Items.Add(new TabItem { Header = "Type", Content = typePanel });

            var save = new Button { Content = "Save", IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            save.Click += async (_, _) => await SaveAsync();
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            cancel.Click += (_, _) => DialogHost.Close(this, false);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(save);
            buttons.Children.Add(cancel);

            var root = new StackPanel { Margin = new Thickness(20) };
            root.Children.Add(_tabs);
            root.Children.Add(buttons);
            Content = root;
        }

        /// <summary>Shows the window; true when a signature was saved.</summary>
        public Task<bool> ShowAsync() => DialogHost.ShowAsync(this, _owner, false);

        /// <summary>
        /// Draws the signature at <paramref name="scale"/>, cropped to the ink, on a transparent background, and
        /// encodes it as PNG. Returns null when there is nothing to save.
        /// </summary>
        public static byte[]? RenderSignature(IReadOnlyList<IReadOnlyList<Point>>? strokes, string? typedText, FontFamily font, double scale = SaveScale)
        {
            Rect bounds;
            Action<DrawingContext> draw;
            if (strokes is { Count: > 0 })
            {
                var points = strokes.SelectMany(s => s).ToArray();
                var half = SignaturePad.InkWidth / 2;
                bounds = new Rect(
                    new Point(points.Min(p => p.X) - half, points.Min(p => p.Y) - half),
                    new Point(points.Max(p => p.X) + half, points.Max(p => p.Y) + half));
                draw = context => SignaturePad.DrawStrokes(context, strokes);
            }
            else if (!string.IsNullOrWhiteSpace(typedText))
            {
                var text = new FormattedText(typedText.Trim(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(font), TypedFontSize, new SolidColorBrush(SignaturePad.InkColor));
                bounds = new Rect(0, 0, text.WidthIncludingTrailingWhitespace, text.Height);
                draw = context => context.DrawText(text, new Point(0, 0));
            }
            else
            {
                return null;
            }

            bounds = bounds.Inflate(CropMargin);
            var size = new PixelSize((int)Math.Ceiling(bounds.Width * scale), (int)Math.Ceiling(bounds.Height * scale));
            using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
            using (var context = bitmap.CreateDrawingContext())
            {
                using (context.PushTransform(Matrix.CreateTranslation(-bounds.X, -bounds.Y)))
                {
                    draw(context);
                }
            }

            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            return stream.ToArray();
        }

        private async Task SaveAsync()
        {
            var drawing = _tabs.SelectedIndex == 0;
            if (drawing ? _pad.IsEmpty : string.IsNullOrWhiteSpace(_typed.Text))
            {
                await MessageDialog.ShowAsync(this, drawing ? "Draw your signature first." : "Type your name first.", Title ?? string.Empty);
                return;
            }

            var png = RenderSignature(drawing ? _pad.Strokes : null, drawing ? null : _typed.Text, _signatureFont);
            if (png is null)
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_savePath)!);
            await File.WriteAllBytesAsync(_savePath, png);
            DialogHost.Close(this, true);
        }
    }
}
