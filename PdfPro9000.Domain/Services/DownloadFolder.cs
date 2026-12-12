namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Where the browser host keeps PDFs it receives, and the checks that keep another user of the same computer from
    /// reading them or redirecting the folder.
    /// </summary>
    public static class DownloadFolder
    {
        private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

        /// <summary>
        /// The folder for the current user: under the per-user temporary folder on Windows, and under the per-user cache
        /// folder elsewhere, because /tmp is shared by every user and a fixed name there can be taken over.
        /// </summary>
        public static string ForCurrentUser()
        {
            if (OperatingSystem.IsWindows())
            {
                return Path.Combine(Path.GetTempPath(), "PdfPro9000", "From browser");
            }

            var cache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            if (string.IsNullOrEmpty(cache) || !Path.IsPathRooted(cache))
            {
                cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
            }

            return Path.Combine(cache, "PdfPro9000", "From browser");
        }

        /// <summary>Creates the folder (only the owner may use it, on Linux) and says whether it is safe to write into.</summary>
        public static bool Prepare(string folder)
        {
            if (!OperatingSystem.IsWindows())
            {
                var parent = Path.GetDirectoryName(folder);
                if (parent is not null && !Directory.Exists(parent))
                {
                    Directory.CreateDirectory(parent, OwnerOnly);
                }

                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder, OwnerOnly);
                }
            }
            else
            {
                Directory.CreateDirectory(folder);
            }

            return IsSafe(folder);
        }

        /// <summary>
        /// False when the folder, or the PdfPro9000 folder above it, is a link to somewhere else, or (on Linux) when other
        /// users can get into it.
        /// </summary>
        public static bool IsSafe(string folder)
        {
            var parent = Path.GetDirectoryName(folder);
            foreach (var path in parent is null ? new[] { folder } : new[] { parent, folder })
            {
                var info = new DirectoryInfo(path);
                if (!info.Exists || info.LinkTarget is not null)
                {
                    return false;
                }
            }

            return OperatingSystem.IsWindows() || (File.GetUnixFileMode(folder) & ~OwnerOnly) == 0;
        }
    }
}
