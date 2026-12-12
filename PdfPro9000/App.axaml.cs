using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PdfPro9000.Dialogs;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Storage;
using PdfPro9000.Services;
using PdfPro9000.Views;

namespace PdfPro9000
{
    /// <summary>
    /// Composition and startup: loads the configuration and settings, applies the theme and opens the main window.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>Set by <see cref="Program"/> before Avalonia starts.</summary>
        public static StartupContext? Startup { get; set; }

        /// <summary>The shared services. Set once during startup, before any window is created.</summary>
        public static AppServices Services { get; private set; } = null!;

        /// <summary>Loads the styles and resources declared in App.axaml.</summary>
        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        /// <summary>Builds the shared services, applies the saved theme and opens the main window, which then handles the command line and any files forwarded by later launches.</summary>
        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
                var configuration = AppConfigurationLoader.Load(AppContext.BaseDirectory, environment);
                Services = new AppServices(new JsonFileSettingsStore(), configuration);
                ThemeManager.Apply(Services.Settings.Theme);
                Services.SettingsChanged += (_, _) => ThemeManager.Apply(Services.Settings.Theme);
                Dispatcher.UIThread.UnhandledException += OnUnhandledException;

                var window = new MainWindow(Services);
                desktop.MainWindow = window;
                desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
                desktop.Exit += (_, _) => Services.Ocr.Dispose();
                var args = Startup?.Args ?? Array.Empty<string>();
                window.Opened += (_, _) => window.HandleStartup(CommandLineParser.Parse(args), false);
                Startup?.Instance.Listen(forwarded =>
                    Dispatcher.UIThread.Post(() => window.HandleStartup(CommandLineParser.Parse(forwarded), true)));
            }

            base.OnFrameworkInitializationCompleted();
        }

        private void OnUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
        {
            // Last-resort boundary: report and keep the window open so unsaved documents aren't lost.
            e.Handled = true;
            var owner = (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            _ = MessageDialog.ShowAsync(owner, $"Something went wrong.\n\n{e.Exception.Message}", "PDF Pro 9000", MessageButtons.Ok, MessageKind.Error);
        }
    }
}
