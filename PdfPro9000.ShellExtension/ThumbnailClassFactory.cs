using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// Creates <see cref="PdfThumbnailProvider"/> objects for COM.
    /// </summary>
    [GeneratedComClass]
    internal sealed partial class ThumbnailClassFactory : IClassFactory
    {
        public int CreateInstance(IntPtr outer, in Guid interfaceId, out IntPtr instance)
        {
            instance = IntPtr.Zero;
            if (outer != IntPtr.Zero)
            {
                return HResults.NoAggregation;
            }

            var unknown = ShellExports.Wrappers.GetOrCreateComInterfaceForObject(new PdfThumbnailProvider(), CreateComInterfaceFlags.None);
            try
            {
                return Marshal.QueryInterface(unknown, interfaceId, out instance);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }

        public int LockServer(bool lockServer) => HResults.Ok;
    }
}
