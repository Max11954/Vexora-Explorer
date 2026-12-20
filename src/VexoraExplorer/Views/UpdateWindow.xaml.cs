using System.ComponentModel;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.Views;

public partial class UpdateWindow : Window
{
    private readonly UpdateService _updateService;
    private UpdateInfo? _available;
    private string? _stagedDirectory;
    private CancellationTokenSource? _cts;
    private bool _busy;

    public UpdateWindow(UpdateService updateService)
    {
        InitializeComponent();
        _updateService = updateService;
        CurrentVersionText.Text = AppInfo.Version;
        Loaded += async (_, _) => await CheckAsync();
        Closing += OnClosing;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_busy)
        {
            e.Cancel = true;
            _cts?.Cancel();
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private async Task CheckAsync()
    {
        if (_busy) return;
        _available = null;
        _stagedDirectory = null;
        CheckButton.IsEnabled = false;
        DownloadButton.IsEnabled = false;
        DownloadButton.Content = "Herunterladen und installieren";
        NotesBox.Text = string.Empty;
        NotesHeader.Text = "RELEASE-INFORMATIONEN";
        ProgressText.Visibility = Visibility.Collapsed;
        DownloadProgressBar.Visibility = Visibility.Collapsed;
        StatusTitle.Text = "Suche nach Updates…";
        StatusText.Text = "Die neueste Version wird bei GitHub abgefragt.";

        try
        {
            var result = await _updateService.CheckForUpdatesAsync(AppInfo.Version);
            _available = result.IsUpdateAvailable ? result.Latest : null;
            var notes = result.Latest is not null ? ReleaseNotes.ToPlainText(result.Latest.Notes) : string.Empty;
            NotesBox.Text = string.IsNullOrWhiteSpace(notes) ? "Keine Release-Informationen vorhanden." : notes;
            if (result.IsUpdateAvailable && result.Latest is not null)
            {
                NotesHeader.Text = $"WAS IST NEU IN VERSION {result.Latest.Version}";
                StatusTitle.Text = $"Version {result.Latest.Version} ist verfügbar";
                StatusText.Text = $"Installiert: {AppInfo.Version} · Veröffentlicht: {result.Latest.PublishedAt.LocalDateTime:dd.MM.yyyy}";
                DownloadButton.Content = "Herunterladen und installieren";
                DownloadButton.IsEnabled = true;
            }
            else
            {
                StatusTitle.Text = "Sie sind auf dem neuesten Stand";
                StatusText.Text = result.Message;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException or IOException)
        {
            StatusTitle.Text = "Updateprüfung fehlgeschlagen";
            StatusText.Text = ex.Message;
            NotesBox.Text = "Die Updatequelle konnte nicht abgefragt werden. Prüfen Sie Ihre Internetverbindung und versuchen Sie es erneut.";
        }
        finally
        {
            CheckButton.IsEnabled = true;
        }
    }

    private async void Check_Click(object sender, RoutedEventArgs e) => await CheckAsync();

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_stagedDirectory is not null)
        {
            try
            {
                _updateService.LaunchUpdater(_stagedDirectory);
                Application.Current.Shutdown();
            }
            catch (FileOperationException ex)
            {
                StatusTitle.Text = "Update konnte nicht gestartet werden";
                StatusText.Text = ex.Message;
            }
            return;
        }

        if (_busy || _available is null) return;
        var update = _available;
        _busy = true;
        _cts = new CancellationTokenSource();
        CheckButton.IsEnabled = false;
        HeaderCloseButton.IsEnabled = false;
        CloseButton.Content = "Abbrechen";
        DownloadButton.Content = "Wird vorbereitet…";
        DownloadButton.IsEnabled = false;
        DownloadProgressBar.Value = 0;
        DownloadProgressBar.Visibility = Visibility.Visible;
        ProgressText.Visibility = Visibility.Visible;
        ProgressText.Text = "0 %";
        StatusTitle.Text = $"Update {update.Version} wird vorbereitet";
        StatusText.Text = "Das Updatepaket wird heruntergeladen und geprüft.";

        var progress = new Progress<UpdateDownloadProgress>(p =>
        {
            DownloadProgressBar.Value = Math.Clamp(p.Percent, 0, 100);
            ProgressText.Text = p.TotalBytes > 0
                ? $"{p.Percent:0} % · {FileFormatting.FormatSize(p.BytesReceived)} von {FileFormatting.FormatSize(p.TotalBytes)}"
                : p.Status;
            StatusText.Text = p.Status;
        });

        try
        {
            var download = await _updateService.DownloadUpdateAsync(update, progress, _cts.Token);
            StatusTitle.Text = "Update wird entpackt…";
            var staged = await _updateService.ExtractUpdateAsync(download, progress, _cts.Token);
            _stagedDirectory = staged;
            StatusTitle.Text = "Update ist bereit";
            StatusText.Text = "Klicken Sie auf „Jetzt neu starten“. Vexora Explorer wird beendet, aktualisiert und automatisch neu gestartet. Ihre Einstellungen und Dateien bleiben erhalten.";
            DownloadProgressBar.Value = 100;
            ProgressText.Text = "Bereit zur Installation";
            DownloadButton.Content = "Jetzt neu starten";
            DownloadButton.IsEnabled = true;
        }
        catch (OperationCanceledException)
        {
            StatusTitle.Text = $"Version {update.Version} ist verfügbar";
            StatusText.Text = "Der Updatevorgang wurde abgebrochen. Sie können ihn erneut starten.";
            DownloadButton.Content = "Herunterladen und installieren";
            DownloadButton.IsEnabled = true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        {
            StatusTitle.Text = "Update fehlgeschlagen";
            StatusText.Text = ex.Message;
            DownloadButton.Content = "Erneut versuchen";
            DownloadButton.IsEnabled = true;
        }
        finally
        {
            _busy = false;
            _cts = null;
            CheckButton.IsEnabled = true;
            HeaderCloseButton.IsEnabled = true;
            CloseButton.Content = "Schließen";
        }
    }

    private void TryClose_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            _cts?.Cancel();
            return;
        }
        Close();
    }
}
