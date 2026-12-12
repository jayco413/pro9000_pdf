using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PdfPro9000.ShellExtension
{
    /// <summary>Explorer hands the file's contents to a thumbnail provider through this interface.</summary>
    [GeneratedComInterface]
    [Guid("B824B49D-22AC-4161-AC8A-9916E8FA3F7F")]
    internal partial interface IInitializeWithStream
    {
        /// <param name="stream">An IStream over the file, read through <see cref="ComStreamReader"/>.</param>
        /// <param name="mode">The access Explorer grants (STGM flags); the provider only reads.</param>
        [PreserveSig]
        int Initialize(IntPtr stream, uint mode);
    }
}
