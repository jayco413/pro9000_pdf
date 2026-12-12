using Avalonia.Controls;

namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// Shows a dialog modally over its owner, or as a plain window when there is no owner yet (during startup).
    /// </summary>
    public static class DialogHost
    {
        /// <summary>Shows a dialog and waits for it to close.</summary>
        /// <param name="dialog">The dialog; it reports its result through <see cref="Close{T}"/>.</param>
        /// <param name="owner">The window to show over; when null or not yet visible the dialog opens on its own, centered on the screen.</param>
        /// <param name="resultWhenNoOwner">The result when a dialog shown without an owner closes without setting one, such as through its title bar.</param>
        /// <returns>The result the dialog closed with.</returns>
        public static Task<T> ShowAsync<T>(Window dialog, Window? owner, T resultWhenNoOwner)
        {
            if (owner is { IsVisible: true })
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                return dialog.ShowDialog<T>(owner);
            }

            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var done = new TaskCompletionSource<T>();
            dialog.Closed += (_, _) => done.TrySetResult(dialog.Tag is T result ? result : resultWhenNoOwner);
            dialog.Show();
            return done.Task;
        }

        /// <summary>Closes a dialog with a result, whether it was shown modally or not.</summary>
        public static void Close<T>(Window dialog, T result)
        {
            dialog.Tag = result;
            dialog.Close(result);
        }
    }
}
