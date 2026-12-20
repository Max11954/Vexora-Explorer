using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using VexoraExplorer.Services;
using VexoraExplorer.ViewModels;
using VexoraExplorer.Views;

namespace VexoraExplorer;

public partial class App : Application
{
    private DialogService? _dialogs;
    private bool _errorDialogOpen;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AppLog.Write($"Startup beginnt. Version={AppInfo.Version}, OS={Environment.OSVersion.VersionString}, Runtime={Environment.Version}");

        try
        {
            var culture = new CultureInfo("de-DE");
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                args.SetObserved();
                AppLog.Write("Unbeobachtete Task-Ausnahme: " + args.Exception);
            };
            AppEvents.UnhandledException += exception => ShowGlobalError("Unerwarteter Fehler", exception.Message);
            AppEvents.UserMessageRequested += (title, message) => ShowGlobalError(title, message);

            var settingsService = new SettingsService();
            var settings = settingsService.Load();
            AppLog.Write($"Einstellungen geladen. Theme={settings.Theme}, Accent={settings.Accent}");
            ThemeManager.Apply(settings.Theme, settings.Accent);

            var shellService = new ShellService();
            var updateService = new UpdateService();
            Window? mainWindow = null;
            _dialogs = new DialogService(() => mainWindow, updateService, shellService);

            AppLog.Write("Erzeuge ViewModel.");
            var viewModel = new MainViewModel(
                settingsService,
                new FileSystemService(),
                new FileOperationService(),
                shellService,
                new PreviewService(),
                _dialogs);

            AppLog.Write("Erzeuge Hauptfenster.");
            mainWindow = new MainWindow(viewModel);
            _dialogs.AttachOwner(mainWindow);
            MainWindow = mainWindow;
            AppLog.Write("Zeige Hauptfenster.");
            mainWindow.Show();
            AppLog.Write("Startup abgeschlossen.");
        }
        catch (Exception ex)
        {
            AppLog.Write("STARTUP FEHLGESCHLAGEN: " + ex);
            try
            {
                MessageBox.Show("Vexora Explorer konnte nicht gestartet werden:\n\n" + ex.Message, "Vexora Explorer", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception)
            {
            }
            Shutdown(1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        AppLog.Write("Dispatcher-Ausnahme: " + e.Exception);
        ShowGlobalError("Unerwarteter Fehler", e.Exception.Message);
    }

    private void ShowGlobalError(string title, string message)
    {
        AppLog.Write($"Globaler Fehlerdialog: {title}: {message}");
        if (_errorDialogOpen || _dialogs is null) return;
        _errorDialogOpen = true;
        try
        {
            if (Dispatcher.CheckAccess())
            {
                _ = _dialogs.ShowMessageAsync(title, string.IsNullOrWhiteSpace(message) ? "Ein unerwarteter Fehler ist aufgetreten." : message, true)
                    .ContinueWith(_ => _errorDialogOpen = false, TaskScheduler.FromCurrentSynchronizationContext());
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _ = _dialogs.ShowMessageAsync(title, string.IsNullOrWhiteSpace(message) ? "Ein unerwarteter Fehler ist aufgetreten." : message, true)
                        .ContinueWith(_ => _errorDialogOpen = false, TaskScheduler.FromCurrentSynchronizationContext());
                }));
            }
        }
        catch (Exception ex)
        {
            AppLog.Write("Fehlerdialog konnte nicht angezeigt werden: " + ex);
            _errorDialogOpen = false;
        }
    }
}
