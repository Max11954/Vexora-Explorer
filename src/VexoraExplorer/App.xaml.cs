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
    private bool _trayMode;
    private bool _shuttingDown;
    private SettingsService? _settingsService;
    private ShellService? _shellService;
    private UpdateService? _updateService;
    private UpdateWatcher? _watcher;
    private TrayIcon? _tray;
    private Window? _mainWindow;

    /// <summary>Startet mit "--tray" ohne Fenster im Infobereich, z. B. für Update-Hinweise nach der Anmeldung.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var arguments = e.Args ?? [];
        _trayMode = arguments.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        AppLog.Write($"Startup beginnt. Version={AppInfo.Version}, OS={Environment.OSVersion.VersionString}, Runtime={Environment.Version}, Hintergrund={_trayMode}");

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

            _settingsService = new SettingsService();
            var settings = _settingsService.Load();
            AppLog.Write($"Einstellungen geladen. Theme={settings.Theme}, Accent={settings.Accent}");
            ThemeManager.Apply(settings.Theme, settings.Accent);

            _shellService = new ShellService();
            _updateService = new UpdateService();
            _dialogs = new DialogService(() => _mainWindow, _updateService, _shellService);

            _tray = new TrayIcon();
            _tray.OpenRequested += () => Dispatcher.BeginInvoke(new Action(() => OpenMainWindow(null)));
            _tray.CheckUpdatesRequested += () => Dispatcher.BeginInvoke(new Action(OpenUpdatesFromTray));
            _tray.ExitRequested += () => Dispatcher.BeginInvoke(new Action(ExitApplication));

            _watcher = new UpdateWatcher(_updateService, AppInfo.Version);
            _watcher.UpdateAvailable += info => Dispatcher.BeginInvoke(new Action(() => OnUpdateAvailable(info)));
            _watcher.CheckFailed += message => AppLog.Write("Automatische Updateprüfung fehlgeschlagen: " + message);
            _watcher.Start();

            if (_trayMode)
            {
                AppLog.Write("Start im Hintergrund (Infobereich). Updateprüfung läuft.");
            }
            else
            {
                OpenMainWindow(null);
                AppLog.Write("Startup abgeschlossen.");
            }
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

    protected override void OnExit(ExitEventArgs e)
    {
        try { _watcher?.Dispose(); } catch (Exception) { }
        try { _tray?.Dispose(); } catch (Exception) { }
        base.OnExit(e);
    }

    private void OpenMainWindow(string? initialPath)
    {
        if (_mainWindow is { IsLoaded: true } existing)
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            existing.Topmost = true;
            existing.Topmost = false;
            existing.Focus();
            return;
        }
        if (_settingsService is null || _dialogs is null || _shellService is null) return;

        AppLog.Write("Erzeuge ViewModel und Hauptfenster.");
        var viewModel = new MainViewModel(
            _settingsService,
            new FileSystemService(),
            new FileOperationService(),
            _shellService,
            new PreviewService(),
            _dialogs);

        var window = new MainWindow(viewModel, initialPath);
        _mainWindow = window;
        MainWindow = window;
        _dialogs.AttachOwner(window);
        window.Closed += OnMainWindowClosed;
        window.Show();
        AppLog.Write("Hauptfenster angezeigt.");
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (ReferenceEquals(_mainWindow, sender)) _mainWindow = null;
        if (!_trayMode) ExitApplication();
    }

    private void OpenUpdatesFromTray()
    {
        OpenMainWindow(null);
        _ = _dialogs?.ShowUpdateAsync();
    }

    private void OnUpdateAvailable(UpdateInfo info)
    {
        AppLog.Write($"Update verfügbar: {info.Version} (installiert: {AppInfo.Version}).");
        _tray?.ShowUpdateNotification(info);
    }

    private void ExitApplication()
    {
        if (_shuttingDown) return;
        _shuttingDown = true;
        try { _watcher?.Dispose(); } catch (Exception) { }
        try { _tray?.Dispose(); } catch (Exception) { }
        Shutdown(0);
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
