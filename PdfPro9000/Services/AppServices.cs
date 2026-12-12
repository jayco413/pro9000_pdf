using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Ocr;
using PdfPro9000.Platform.Security;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Composition root: the single set of service instances shared by every window.
    /// </summary>
    public sealed class AppServices
    {
        /// <summary>Creates the services and loads the saved settings.</summary>
        /// <param name="settingsStore">Where settings are loaded from and saved to.</param>
        /// <param name="configuration">The deployment configuration read from the appsettings files.</param>
        public AppServices(ISettingsStore settingsStore, AppConfiguration configuration)
        {
            SettingsStore = settingsStore;
            Configuration = configuration;
            Settings = settingsStore.Load();
        }

        /// <summary>Raised after <see cref="UpdateSettings"/> changes the settings, so windows and the theme can follow.</summary>
        public event EventHandler? SettingsChanged;

        /// <summary>Where the person's settings are saved.</summary>
        public ISettingsStore SettingsStore { get; }

        /// <summary>Values fixed by the deployment's appsettings files rather than chosen by the person.</summary>
        public AppConfiguration Configuration { get; }

        /// <summary>The person's current settings. Treat as read-only; change them through <see cref="UpdateSettings"/>.</summary>
        public AppSettings Settings { get; private set; }

        /// <summary>The time source for timestamps such as signature dates.</summary>
        public IClock Clock { get; } = new SystemClock();

        /// <summary>Text recognition for scanned pages; disposed when the app exits.</summary>
        public OcrService Ocr { get; } = new();

        /// <summary>Edits passwords and permissions; a new editor each time, using the shared clock.</summary>
        public PdfSecurityEditor Security => new(Clock);

        /// <summary>
        /// Applies a change to the settings, persists it and notifies listeners. A settings file that can't be
        /// written (busy, read-only) keeps the change for this session only.
        /// </summary>
        public void UpdateSettings(Action<AppSettings> change)
        {
            var copy = Settings.Clone();
            change(copy);
            Settings = copy;
            try
            {
                SettingsStore.Save(copy);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Keep working with the in-memory settings; the next change tries to save again.
            }

            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Moves a file to the top of the recent files list.</summary>
        public void AddRecentFile(string path) =>
            UpdateSettings(s => s.RecentFiles = RecentFilesList.Add(s.RecentFiles, path, Configuration.MaxRecentFiles));

        /// <summary>Drops a file that no longer opens from the recent files list.</summary>
        public void RemoveRecentFile(string path) =>
            UpdateSettings(s => s.RecentFiles = RecentFilesList.Remove(s.RecentFiles, path));
    }
}
