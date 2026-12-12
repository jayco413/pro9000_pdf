using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PdfPro9000.BrowserHost
{
    /// <summary>
    /// Starts a process outside the job the browser put this host in. Firefox (and Chrome, depending on settings) kills
    /// every process in the host's job when the host exits, which would close the app the moment it opened.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static partial class WindowsProcess
    {
        private const uint CreateBreakawayFromJob = 0x01000000;
        private const int ErrorAccessDenied = 5;

        /// <summary>
        /// Starts <paramref name="app"/> with <paramref name="path"/> outside the job, inheriting no handles. False when
        /// the job doesn't allow breaking away; the caller then starts the app the ordinary way.
        /// </summary>
        /// <exception cref="System.ComponentModel.Win32Exception">The app couldn't be started for another reason.</exception>
        public static bool TryStartOutsideJob(string app, string path)
        {
            var commandLine = Marshal.StringToHGlobalUni("\"" + app + "\" \"" + path + "\"");
            try
            {
                var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
                if (!CreateProcessW(app, commandLine, IntPtr.Zero, IntPtr.Zero, false, CreateBreakawayFromJob, IntPtr.Zero, null, ref startup, out var info))
                {
                    var error = Marshal.GetLastPInvokeError();
                    return error == ErrorAccessDenied ? false : throw new System.ComponentModel.Win32Exception(error);
                }

                CloseHandle(info.Thread);
                CloseHandle(info.Process);
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(commandLine);
            }
        }

        [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool CreateProcessW(
            string applicationName,
            IntPtr commandLine,
            IntPtr processAttributes,
            IntPtr threadAttributes,
            [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
            uint creationFlags,
            IntPtr environment,
            string? currentDirectory,
            ref StartupInfo startupInfo,
            out ProcessInformation processInformation);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool CloseHandle(IntPtr handle);
    }
}
