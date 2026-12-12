using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;

namespace PdfPro9000.Views
{
    /// <summary>
    /// One page in the thumbnail list. The document view renders the image while the item is on screen (or close)
    /// and releases it when it scrolls far away, so long documents don't keep every thumbnail in memory.
    /// </summary>
    public sealed class ThumbnailItem : INotifyPropertyChanged
    {
        private Bitmap? _image;
        private string _pageLabel = string.Empty;

        /// <summary>Creates the item for a page, without an image yet.</summary>
        /// <param name="index">The zero-based page index.</param>
        /// <param name="width">The thumbnail width in device-independent units.</param>
        /// <param name="height">The thumbnail height, following the page's shape.</param>
        public ThumbnailItem(int index, double width, double height)
        {
            Index = index;
            Width = width;
            Height = height;
        }

        /// <summary>Raised when the image or label changes, so the list updates.</summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>The zero-based page index.</summary>
        public int Index { get; }

        /// <summary>The caption: the page number, with the document's own page label first when it differs.</summary>
        public string Label
        {
            get
            {
                var number = (Index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
                return _pageLabel.Length == 0 || _pageLabel == number ? number : $"{_pageLabel} ({number})";
            }
        }

        /// <summary>The document's label for this page, such as "iv"; empty when it has none.</summary>
        public string PageLabel
        {
            get => _pageLabel;
            set
            {
                if (_pageLabel != value)
                {
                    _pageLabel = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(Label));
                }
            }
        }

        /// <summary>The thumbnail width in device-independent units.</summary>
        public double Width { get; }

        /// <summary>The thumbnail height in device-independent units, following the page's shape.</summary>
        public double Height { get; }

        /// <summary>True when the image is missing or out of date and should be rendered when shown.</summary>
        public bool NeedsImage => _image is null || IsStale;

        /// <summary>True when the page changed since the image was rendered; the old image shows until replaced.</summary>
        public bool IsStale { get; private set; }

        /// <summary>The rendered thumbnail, or null when not rendered or released. Setting it clears the stale flag and frees the image it replaces.</summary>
        public Bitmap? Image
        {
            get => _image;
            set
            {
                var old = _image;
                _image = value;
                IsStale = false;
                OnPropertyChanged();
                if (!ReferenceEquals(old, value))
                {
                    old?.Dispose();
                }
            }
        }

        /// <summary>Marks the image out of date; it is rendered again the next time it is on screen.</summary>
        public void Invalidate() => IsStale = true;

        /// <summary>Frees the image of a thumbnail scrolled far out of view, or of a list that was rebuilt.</summary>
        public void Release()
        {
            if (_image is not null)
            {
                Image = null;
            }
        }

        private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
