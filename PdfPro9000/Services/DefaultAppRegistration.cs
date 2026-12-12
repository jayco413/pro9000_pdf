using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Checks whether PDF Pro 9000 opens .pdf files, and opens the Windows page where the person can make it so.
    /// Windows doesn't let apps set themselves as the default, so the final click is always the person's. On other
    /// systems the package manager registers the app, and these checks report nothing to offer.
    /// </summary>
    public static class DefaultAppRegistration
    {
        /// <summary>The ProgID the installer registers for PDF files.</summary>
        public const string ProgId = "PdfPro9000.Document";

        /// <summary>The name the installer registers under RegisteredApplications; Settings looks the app up by it.</summary>
        public const string RegisteredName = "PDF Pro 9000";

        /// <summary>True when the installer registered the app, so Windows can offer it as a default.</summary>
        public static bool IsRegistered() => OperatingSystem.IsWindows() && IsRegisteredOnWindows();

        /// <summary>True when the current user's choice for .pdf is PDF Pro 9000.</summary>
        public static bool IsDefault() => OperatingSystem.IsWindows() && IsDefaultOnWindows();

        /// <summary>Opens Settings at PDF Pro 9000's Default apps page, where one click sets it for PDFs.</summary>
        [SupportedOSPlatform("windows")]
        public static void OpenDefaultAppsSettings()
        {
            var uri = "ms-settings:defaultapps?registeredAppMachine=" + Uri.EscapeDataString(RegisteredName);
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }

        [SupportedOSPlatform("windows")]
        private static bool IsRegisteredOnWindows()
        {
            using var key = Registry.ClassesRoot.OpenSubKey(ProgId);
            return key is not null;
        }

        [SupportedOSPlatform("windows")]
        private static bool IsDefaultOnWindows()
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf\UserChoice");
            return string.Equals(key?.GetValue("ProgId") as string, ProgId, StringComparison.OrdinalIgnoreCase);
        }
    }
}
