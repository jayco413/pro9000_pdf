using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PdfPro9000.ShellExtension
{
    /// <summary>Explorer asks for a thumbnail bitmap through this interface.</summary>
    [GeneratedComInterface]
    [Guid("E357FCCD-A995-4576-B01F-234630154E96")]
    internal partial interface IThumbnailProvider
    {
        /// <param name="size">Largest side of the thumbnail, in pixels.</param>
        /// <param name="bitmap">An HBITMAP that Explorer takes ownership of.</param>
        /// <param name="alphaType">WTS_ALPHATYPE of the bitmap.</param>
        [PreserveSig]
        int GetThumbnail(uint size, out IntPtr bitmap, out int alphaType);
    }
}
