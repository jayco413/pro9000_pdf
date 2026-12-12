using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Storage
{
    /// <summary>
    /// Stores settings as JSON in %LOCALAPPDATA%\PdfPro9000\settings.json.
    /// </summary>
    public sealed class JsonFileSettingsStore : ISettingsStore
    {
        private readonly string _path;

        /// <param name="path">The settings file; by default <c>settings.json</c> in the app's data folder.</param>
        public JsonFileSettingsStore(string? path = null)
        {
            _path = path ?? Path.Combine(AppFolders.Data, "settings.json");
        }

        /// <summary>True when the last <see cref="Load"/> fell back to defaults because the file couldn't be read.</summary>
        public bool LastLoadFailed { get; private set; }

        /// <summary>
        /// Loads saved settings; a missing, locked or unreadable file falls back to the defaults so the app still starts.
        /// </summary>
        public AppSettings Load()
        {
            LastLoadFailed = false;
            try
            {
                return File.Exists(_path) ? SettingsSerializer.Deserialize(File.ReadAllText(_path)) : new AppSettings();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LastLoadFailed = true;
                return new AppSettings();
            }
        }

        /// <summary>Writes the settings to a temporary file and then moves it over the old one, so an interrupted save can't leave a half-written file.</summary>
        public void Save(AppSettings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, SettingsSerializer.Serialize(settings));
            File.Move(temp, _path, overwrite: true);
        }
    }
}
