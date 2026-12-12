using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// The DLL's COM entry points. Registration is done by the installer, not by DllRegisterServer.
    /// </summary>
    public static class ShellExports
    {
        internal static StrategyBasedComWrappers Wrappers { get; } = new();

        /// <summary>
        /// COM's request for a class factory. Only the thumbnail provider's class is served; any other class gets
        /// CLASS_E_CLASSNOTAVAILABLE.
        /// </summary>
        [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
        public static unsafe int DllGetClassObject(Guid* classId, Guid* interfaceId, IntPtr* instance)
        {
            if (instance is null)
            {
                return HResults.Pointer;
            }

            *instance = IntPtr.Zero;
            if (classId is null || interfaceId is null || *classId != ShellExtensionIds.ThumbnailProvider)
            {
                return HResults.ClassNotAvailable;
            }

            var unknown = Wrappers.GetOrCreateComInterfaceForObject(new ThumbnailClassFactory(), CreateComInterfaceFlags.None);
            try
            {
                return Marshal.QueryInterface(unknown, *interfaceId, out *instance);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }

        /// <summary>Native AOT code can't be unloaded from a process, so the DLL always stays loaded.</summary>
        [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
        public static int DllCanUnloadNow() => HResults.False;
    }
}
