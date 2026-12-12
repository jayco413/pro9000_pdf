using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Loads and saves user preferences.
    /// </summary>
    public interface ISettingsStore
    {
        /// <summary>True when the last <see cref="Load"/> fell back to defaults because the file couldn't be read.</summary>
        bool LastLoadFailed { get; }

        /// <summary>Reads the saved preferences, or defaults when there are none or they can't be read.</summary>
        AppSettings Load();

        /// <summary>Writes <paramref name="settings"/> so the next session loads them.</summary>
        void Save(AppSettings settings);
    }
}
