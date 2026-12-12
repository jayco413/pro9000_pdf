using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace PdfPro9000.Services
{
    /// <summary>
    /// The system's open, save and folder pickers, returning local paths. Files that aren't on the local disk
    /// (such as some cloud locations) are skipped, since the PDF engine reads from disk.
    /// </summary>
    public static class FileDialogs
    {
        /// <summary>Shows the open picker.</summary>
        /// <param name="multiple">True to let the person choose more than one file.</param>
        /// <param name="types">The file type filters, the first one selected.</param>
        /// <returns>The local paths chosen; empty when canceled.</returns>
        /// <param name="owner">The window the picker belongs to.</param>
        /// <param name="title">The picker's title.</param>
        public static async Task<IReadOnlyList<string>> OpenFilesAsync(TopLevel owner, string title, bool multiple, params FilePickerFileType[] types)
        {
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = multiple,
                FileTypeFilter = types,
            });
            return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
        }

        /// <summary>Shows the open picker for one file.</summary>
        /// <returns>The local path chosen, or null when canceled.</returns>
        public static async Task<string?> OpenFileAsync(TopLevel owner, string title, params FilePickerFileType[] types) =>
            (await OpenFilesAsync(owner, title, false, types)).FirstOrDefault();

        /// <summary>Shows the save picker, which asks before replacing an existing file.</summary>
        /// <param name="owner">The window the picker belongs to.</param>
        /// <param name="title">The picker's title.</param>
        /// <param name="suggestedName">The file name filled in to start with.</param>
        /// <param name="extension">The extension added when the person types a name without one.</param>
        /// <param name="initialFolder">Where the picker starts, or null for the system's choice.</param>
        /// <param name="types">The file type filters, the first one selected.</param>
        /// <returns>The local path chosen, or null when canceled.</returns>
        public static async Task<string?> SaveFileAsync(TopLevel owner, string title, string suggestedName, string extension, string? initialFolder, params FilePickerFileType[] types)
        {
            var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = suggestedName,
                DefaultExtension = extension,
                FileTypeChoices = types,
                ShowOverwritePrompt = true,
                SuggestedStartLocation = initialFolder is null ? null : await owner.StorageProvider.TryGetFolderFromPathAsync(initialFolder),
            });
            return file?.TryGetLocalPath();
        }

        /// <summary>Shows the folder picker.</summary>
        /// <param name="initialFolder">Where the picker starts, or null for the system's choice.</param>
        /// <returns>The local folder chosen, or null when canceled.</returns>
        /// <param name="owner">The window the picker belongs to.</param>
        /// <param name="title">The picker's title.</param>
        public static async Task<string?> PickFolderAsync(TopLevel owner, string title, string? initialFolder)
        {
            var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                SuggestedStartLocation = initialFolder is null ? null : await owner.StorageProvider.TryGetFolderFromPathAsync(initialFolder),
            });
            return folders.Select(f => f.TryGetLocalPath()).OfType<string>().FirstOrDefault();
        }
    }
}
