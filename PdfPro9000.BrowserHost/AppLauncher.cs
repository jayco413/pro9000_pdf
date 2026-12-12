using System.ComponentModel;
using System.Diagnostics;

namespace PdfPro9000.BrowserHost
{
    /// <summary>
    /// Starts PDF Pro 9000 with a file. The app forwards the file to a window that is already open, so this works
    /// whether or not the app is running.
    /// </summary>
    public static class AppLauncher
    {
        /// <summary>Opens <paramref name="path"/> in PDF Pro 9000.</summary>
        /// <exception cref="IOException">PDF Pro 9000 can't be found or started; the message is shown in the browser.</exception>
        public static void Open(string path)
        {
            var app = FindApp() ?? throw new IOException("PDF Pro 9000 couldn't be found. Reinstall it.");
            try
            {
                if (OperatingSystem.IsWindows() && WindowsProcess.TryStartOutsideJob(app, path))
                {
                    return;
                }

                using var process = System.Diagnostics.Process.Start(StartInfo(app, path));
            }
            catch (Win32Exception ex)
            {
                throw new IOException("PDF Pro 9000 couldn't be started: " + ex.Message, ex);
            }
        }

        /// <summary>The app sits next to the host, or one folder up when the host has its own folder (as installed).</summary>
        private static string? FindApp()
        {
            var name = OperatingSystem.IsWindows() ? "PdfPro9000.exe" : "PdfPro9000";
            var here = AppContext.BaseDirectory;
            return new[] { Path.Combine(here, name), Path.Combine(here, "..", name) }
                .Select(Path.GetFullPath)
                .FirstOrDefault(File.Exists);
        }

        /// <summary>
        /// The browser's pipes are this process's standard handles, and the app runs long after the host exits. If the
        /// app inherited them, the browser would never see the host finish; so on Windows the shell starts the app
        /// (no inherited handles), and elsewhere the app gets its own standard streams.
        /// </summary>
        private static ProcessStartInfo StartInfo(string app, string path)
        {
            if (OperatingSystem.IsWindows())
            {
                return new ProcessStartInfo(app, "\"" + path + "\"") { UseShellExecute = true };
            }

            var info = new ProcessStartInfo(app)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            info.ArgumentList.Add(path);
            return info;
        }
    }
}
