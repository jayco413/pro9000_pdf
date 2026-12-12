using System.Text.Json;
using System.Text.Json.Serialization;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Reads and writes <see cref="AppSettings"/> as JSON. Unknown or malformed content falls back to defaults so a
    /// damaged settings file never stops the app from starting.
    /// </summary>
    public static class SettingsSerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },
        };

        /// <summary>Writes the settings as indented JSON, with enums as names.</summary>
        public static string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, Options);

        /// <summary>Reads settings from JSON, filling missing values with defaults and keeping ink width and text size in range. Malformed JSON gives the defaults.</summary>
        public static AppSettings Deserialize(string json)
        {
            try
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
                settings.RecentFiles ??= new List<string>();
                // JSON drops the dictionary's comparer, and file paths on Windows are case-insensitive.
                settings.LastPages = new Dictionary<string, int>(settings.LastPages ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
                settings.AuthorName ??= string.Empty;
                settings.SignatureImagePath ??= string.Empty;
                settings.InkWidth = Math.Clamp(settings.InkWidth, 0.5, 20);
                settings.TextSize = Math.Clamp(settings.TextSize, 4, 144);
                return settings;
            }
            catch (JsonException)
            {
                return new AppSettings();
            }
        }
    }
}
