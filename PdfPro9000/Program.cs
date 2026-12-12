using Avalonia;
using PdfPro9000.Platform.Process;

namespace PdfPro9000
{
    /// <summary>
    /// Entry point: hands the files to an instance that is already running, or starts the app.
    /// </summary>
    internal static class Program
    {
        private const int ForwardAttempts = 3;

        [STAThread]
        public static int Main(string[] args)
        {
            using var instance = new SingleInstanceChannel("PdfPro9000");
            if (!instance.IsPrimary)
            {
                // Open the files in the running window instead of starting a second copy.
                var forwarded = args.Length == 0 ? new[] { "--activate" } : args;
                for (var attempt = 0; attempt < ForwardAttempts; attempt++)
                {
                    if (instance.TrySend(forwarded))
                    {
                        return 0;
                    }
                }

                NativeMessage.Show("PDF Pro 9000 is already running but isn't responding. Close it and try again.", "PDF Pro 9000");
                return 1;
            }

            App.Startup = new StartupContext(instance, args);
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        /// <summary>Configures Avalonia; also used by the XAML previewer.</summary>
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();
    }
}
