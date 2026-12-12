using System.Runtime.InteropServices;

namespace PdfPro9000.BrowserHost
{
    /// <summary>Win32 PROCESS_INFORMATION: handles the caller must close.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ProcessInformation
    {
        public IntPtr Process;
        public IntPtr Thread;
        public int ProcessId;
        public int ThreadId;
    }
}
