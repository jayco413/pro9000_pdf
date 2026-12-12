using System.Text;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Turns a name suggested by a web page into a safe file name for a downloaded PDF. The name comes from outside, so
    /// folders, characters Windows forbids, device names and overlong names are all removed.
    /// </summary>
    public static class DownloadNames
    {
        /// <summary>Longest name kept, before the extension.</summary>
        public const int MaxStemLength = 100;

        private const string Fallback = "document";

        private static readonly HashSet<string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>A file name ending in .pdf that is safe on Windows and Linux.</summary>
        public static string Safe(string? suggested)
        {
            var name = suggested ?? string.Empty;
            var slash = name.LastIndexOfAny(['/', '\\']);
            if (slash >= 0)
            {
                name = name[(slash + 1)..];
            }

            var builder = new StringBuilder(name.Length);
            foreach (var c in name)
            {
                builder.Append(char.IsControl(c) || "<>:\"|?*".Contains(c) ? '_' : c);
            }

            var stem = builder.ToString();
            if (stem.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                stem = stem[..^4];
            }

            stem = stem.Trim().TrimEnd('.').Trim();
            if (stem.Length > MaxStemLength)
            {
                stem = stem[..MaxStemLength].TrimEnd();
            }

            if (stem.Length == 0 || stem.All(c => c == '.' || c == '_'))
            {
                stem = Fallback;
            }

            var device = stem.Split('.')[0];
            if (DeviceNames.Contains(device))
            {
                stem = "_" + stem;
            }

            return stem + ".pdf";
        }

        /// <summary>The name itself when no file in the folder has it, otherwise "name (2).pdf", "name (3).pdf" and so on.</summary>
        public static string Unique(string name, Func<string, bool> taken)
        {
            if (!taken(name))
            {
                return name;
            }

            var stem = Path.GetFileNameWithoutExtension(name);
            var extension = Path.GetExtension(name);
            for (var n = 2; ; n++)
            {
                var candidate = $"{stem} ({n}){extension}";
                if (!taken(candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
