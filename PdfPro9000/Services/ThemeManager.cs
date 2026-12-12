using Avalonia;
using Avalonia.Styling;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Applies the Fluent theme in light, dark or the system's mode.
    /// </summary>
    public static class ThemeManager
    {
        /// <summary>Switches the whole app to light, dark or the system's theme.</summary>
        public static void Apply(AppTheme theme)
        {
            if (Application.Current is { } app)
            {
                app.RequestedThemeVariant = theme switch
                {
                    AppTheme.Light => ThemeVariant.Light,
                    AppTheme.Dark => ThemeVariant.Dark,
                    _ => ThemeVariant.Default,
                };
            }
        }
    }
}
