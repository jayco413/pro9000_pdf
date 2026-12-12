using System.Runtime.InteropServices;

namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// Finds the folder this DLL was loaded from (Explorer's process is elsewhere).
    /// </summary>
    internal static class ModuleLocator
    {
        /// <returns>The folder, or null when this code isn't running from a native module (such as under tests).</returns>
        public static unsafe string? ModuleFolder()
        {
            delegate* unmanaged<int> anchor = &ShellExports.DllCanUnloadNow;
            if (!NativeMethods.GetModuleHandleEx(NativeMethods.GetModuleFromAddress | NativeMethods.GetModuleUnchangedRefCount, (IntPtr)anchor, out var module))
            {
                return null;
            }

            var buffer = stackalloc char[1024];
            var length = NativeMethods.GetModuleFileName(module, buffer, 1024);
            if (length == 0 || length >= 1024)
            {
                return null;
            }

            var path = new string(buffer, 0, (int)length);
            var name = Path.GetFileName(path);
            return name.Equals("PdfPro9000.ShellExtension.dll", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(path) : null;
        }
    }
}
