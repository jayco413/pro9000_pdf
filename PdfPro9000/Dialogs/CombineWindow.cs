using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using PdfPro9000.Services;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// Collects PDF and image files in the order they should be combined into one PDF.
    /// </summary>
    public sealed class CombineWindow : Window
    {
        private readonly Window? _owner;
        private readonly ObservableCollection<string> _files = new();
        private readonly ListBox _list;

        /// <summary>Creates the window with the files to start from, which the person can reorder, add to or remove.</summary>
        /// <param name="owner">The window to show over, or null during startup.</param>
        /// <param name="initialFiles">Paths already chosen, in order.</param>
        public CombineWindow(Window? owner, IEnumerable<string> initialFiles)
        {
            _owner = owner;
            Title = "Combine files";
            Width = 640;
            Height = 460;
            MinWidth = 480;
            MinHeight = 320;
            ShowInTaskbar = false;
            Tag = false;
            foreach (var file in initialFiles)
            {
                _files.Add(file);
            }

            _list = new ListBox { ItemsSource = _files, SelectionMode = SelectionMode.Multiple };
            DragDrop.SetAllowDrop(_list, true);
            _list.AddHandler(DragDrop.DragOverEvent, OnDragOver);
            _list.AddHandler(DragDrop.DropEvent, OnDrop);

            var side = new StackPanel { Margin = new Thickness(12, 0, 0, 0), Width = 130, Spacing = 8 };
            side.Children.Add(MakeButton("Add files...", async (_, _) => await AddFilesAsync()));
            side.Children.Add(MakeButton("Remove", (_, _) => Remove()));
            side.Children.Add(MakeButton("Move up", (_, _) => Move(-1)));
            side.Children.Add(MakeButton("Move down", (_, _) => Move(1)));

            var combine = new Button { Content = "Combine", IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            combine.Click += async (_, _) =>
            {
                if (_files.Count == 0)
                {
                    await MessageDialog.ShowAsync(this, "Add at least one file.", Title ?? string.Empty);
                    return;
                }

                DialogHost.Close(this, true);
            };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            cancel.Click += (_, _) => DialogHost.Close(this, false);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(combine);
            buttons.Children.Add(cancel);

            var grid = new Grid { Margin = new Thickness(16), RowDefinitions = new RowDefinitions("Auto,*,Auto"), ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var hint = new TextBlock { Text = "Files are combined from top to bottom. Drag files here to add them.", Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetColumnSpan(hint, 2);
            Grid.SetRow(_list, 1);
            Grid.SetRow(side, 1);
            Grid.SetColumn(side, 1);
            Grid.SetRow(buttons, 2);
            Grid.SetColumnSpan(buttons, 2);
            grid.Children.Add(hint);
            grid.Children.Add(_list);
            grid.Children.Add(side);
            grid.Children.Add(buttons);
            Content = grid;
        }

        /// <summary>The paths to combine, in the order chosen; read after <see cref="ShowAsync"/> returns true.</summary>
        public IReadOnlyList<string> Files => _files;

        /// <summary>Shows the window; true when the person chose Combine.</summary>
        public Task<bool> ShowAsync() => DialogHost.ShowAsync(this, _owner, false);

        private static Button MakeButton(string text, EventHandler<RoutedEventArgs> click)
        {
            var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
            button.Click += click;
            return button;
        }

        private async Task AddFilesAsync()
        {
            foreach (var file in await FileDialogs.OpenFilesAsync(this, "Add files", true, FileTypes.PdfAndImages, FileTypes.Pdf, FileTypes.Images))
            {
                _files.Add(file);
            }
        }

        private void Remove()
        {
            foreach (var file in _list.SelectedItems?.Cast<string>().ToList() ?? new List<string>())
            {
                _files.Remove(file);
            }
        }

        private void Move(int direction)
        {
            var index = _list.SelectedIndex;
            var target = index + direction;
            if (index < 0 || target < 0 || target >= _files.Count)
            {
                return;
            }

            _files.Move(index, target);
            _list.SelectedIndex = target;
        }

        private void OnDragOver(object? sender, DragEventArgs e)
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDrop(object? sender, DragEventArgs e)
        {
            foreach (var path in (e.DataTransfer.TryGetFiles() ?? Array.Empty<IStorageItem>()).Select(f => f.TryGetLocalPath()).OfType<string>())
            {
                if (SourceFileLoader.IsSupported(path))
                {
                    _files.Add(path);
                }
            }
        }
    }
}
