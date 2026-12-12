using Avalonia;
using Avalonia.Media.Imaging;

namespace PdfPro9000.Views
{
    /// <summary>
    /// The rendered images of one page: a whole-page preview at modest resolution, and a sharp render of the part
    /// in view at the current zoom. Replacing or clearing an image frees the old one right away.
    /// </summary>
    public sealed class PageBitmaps : IDisposable
    {
        private Bitmap? _preview;
        private Bitmap? _detail;

        /// <summary>The whole-page image at modest resolution; setting it frees the one it replaces.</summary>
        public Bitmap? Preview
        {
            get => _preview;
            set
            {
                if (!ReferenceEquals(_preview, value))
                {
                    _preview?.Dispose();
                    _preview = value;
                }
            }
        }

        /// <summary>The document version the preview was rendered from; -1 when it must be rendered again.</summary>
        public int PreviewVersion { get; set; } = -1;

        /// <summary>The sharp render of the part of the page in view; setting it frees the one it replaces.</summary>
        public Bitmap? Detail
        {
            get => _detail;
            set
            {
                if (!ReferenceEquals(_detail, value))
                {
                    _detail?.Dispose();
                    _detail = value;
                }
            }
        }

        /// <summary>Where the detail image sits on the page, in device-independent units at <see cref="DetailScale"/>.</summary>
        public Rect DetailRect { get; set; }

        /// <summary>The zoom the detail image was rendered at, so it can be scaled while a new render is made.</summary>
        public double DetailScale { get; set; }

        /// <summary>The document version the detail image was rendered from; -1 when it must be rendered again.</summary>
        public int DetailVersion { get; set; } = -1;

        /// <summary>Frees both images.</summary>
        public void Dispose()
        {
            Preview = null;
            Detail = null;
        }
    }
}
