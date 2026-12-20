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
    private WinEHotkey? _winEHotkey;
    private ExplorerTakeover? _takeover;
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

            // Windows+E abfangen, wenn Vexora Explorer den Windows Explorer ersetzt.
            // Auf neuen Windows-11-Builds (26H2) schickt Windows Win+E direkt an den Explorer
            // und ignoriert dabei den opennewwindow-Registry-Eintrag.
            if (ExplorerIntegration.IsReplacementActive())
            {
                _winEHotkey = new WinEHotkey(() => Dispatcher.BeginInvoke(new Action(OpenThisPcWindow)));
                if (_winEHotkey.Start())
                {
                    AppLog.Write("Windows+E-Ersatz aktiv (Tastatur-Hook).");
                }
                else
                {
                    AppLog.Write($"Windows+E-Hook konnte nicht installiert werden (Fehler {_winEHotkey.LastError}).");
                    _winEHotkey.Dispose();
                    _winEHotkey = null;
                }

                // Neue Windows-Explorer-Fenster (Taskleisten-Symbol, Verknüpfungen, Sonderfälle) übernehmen:
                // Explorer-Fenster schließen und denselben Ort in Vexora Explorer öffnen.
                _takeover = new ExplorerTakeover(argument => OpenNewWindow(argument, "Explorer-Übernahme"), Dispatcher);
                if (_takeover.Start())
                {
                    AppLog.Write("Explorer-Übernahme aktiv (neue Explorer-Fenster werden zu Vexora Explorer).");
                }
                else
                {
                    AppLog.Write("Explorer-Übernahme konnte nicht gestartet werden.");
                    _takeover.Dispose();
                    _takeover = null;
                }
            }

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
        try { _takeover?.Dispose(); } catch (Exception) { }
        try { _winEHotkey?.Dispose(); } catch (Exception) { }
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
        if (_trayMode) return;

        // Solange Vexora Explorer den Windows Explorer ersetzt, läuft die App nach dem Schließen des Fensters
        // im Hintergrund weiter: Windows+E und die Übernahme neuer Explorer-Fenster bleiben so immer aktiv.
        // Beenden lässt sich Vexora Explorer über das Symbol im Infobereich.
        if (ExplorerIntegration.IsReplacementActive() && !HasOtherVexoraInstance())
        {
            _trayMode = true;
            AppLog.Write("Fenster geschlossen. Vexora Explorer läuft im Hintergrund weiter (Windows+E und Explorer-Ersatz bleiben aktiv).");
            _tray?.ShowInfo("Vexora Explorer", "Vexora Explorer läuft im Hintergrund weiter. Windows+E und der Explorer-Ersatz bleiben aktiv. Beenden über das Symbol im Infobereich.");
            return;
        }

        ExitApplication();
    }

    private static bool HasOtherVexoraInstance()
    {
        try
        {
            var current = Environment.ProcessId;
            foreach (var process in System.Diagnostics.Process.GetProcessesByName("VexoraExplorer"))
            {
                using (process)
                {
                    if (process.Id != current) return true;
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
        }
        return false;
    }

    private void OpenUpdatesFromTray()
    {
        OpenMainWindow(null);
        _ = _dialogs?.ShowUpdateAsync();
    }

    /// <summary>Öffnet ein neues Vexora-Fenster mit der Ansicht „Dieser PC“ (für Windows+E).</summary>
    private void OpenThisPcWindow() => OpenNewWindow("Dieser PC", "Windows+E");

    /// <summary>Startet ein neues Vexora-Explorer-Fenster für den angegebenen Ort (Pfad oder „Dieser PC“).</summary>
    private void OpenNewWindow(string argument, string context)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            {
                exe = Path.Combine(AppContext.BaseDirectory, "VexoraExplorer.exe");
            }
            if (!File.Exists(exe))
            {
                AppLog.Write(context + ": VexoraExplorer.exe wurde nicht gefunden.");
                return;
            }
            var startInfo = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory };
            startInfo.ArgumentList.Add(argument);
            System.Diagnostics.Process.Start(startInfo)?.Dispose();
            AppLog.Write($"{context}: Vexora Explorer geöffnet ({argument}).");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            AppLog.Write(context + ": Start fehlgeschlagen: " + ex.Message);
        }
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
        try { _takeover?.Dispose(); } catch (Exception) { }
        try { _winEHotkey?.Dispose(); } catch (Exception) { }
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
