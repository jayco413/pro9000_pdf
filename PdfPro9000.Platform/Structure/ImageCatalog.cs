using PdfPro9000.Domain.Models;
using PdfSharp.Pdf;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// What a size-reduction scan found: every image and form it reached, and every XObject dictionary that names them.
    /// </summary>
    internal sealed class ImageCatalog
    {
        public Dictionary<int, XObjectInfo> Known { get; } = new();

        /// <summary>Images by object number.</summary>
        public Dictionary<int, PdfDictionary> Images { get; } = new();

        /// <summary>The /XObject dictionaries of the pages and forms scanned, so duplicate images can be repointed.</summary>
        public List<PdfDictionary> XObjectDictionaries { get; } = new();

        /// <summary>True when some content couldn't be read, so drawn sizes may be too small to trust.</summary>
        public bool ScanIncomplete { get; set; }
    }
}
