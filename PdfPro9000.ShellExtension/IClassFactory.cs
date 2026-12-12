using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PdfPro9000.ShellExtension
{
    /// <summary>The COM class factory interface Explorer uses to create the thumbnail provider.</summary>
    [GeneratedComInterface]
    [Guid("00000001-0000-0000-C000-000000000046")]
    internal partial interface IClassFactory
    {
        [PreserveSig]
        int CreateInstance(IntPtr outer, in Guid interfaceId, out IntPtr instance);

        [PreserveSig]
        int LockServer([MarshalAs(UnmanagedType.Bool)] bool lockServer);
    }
}
