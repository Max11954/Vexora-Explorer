using System.Text.Json;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>
/// Prüft im Hintergrund regelmäßig GitHub-Releases auf eine neuere Version und meldet jede Version
/// genau einmal. Die App kontaktiert dafür nur die öffentliche Release-API; es werden keine
/// persönlichen Daten übertragen.
/// </summary>
public sealed class UpdateWatcher : IDisposable
{
    private readonly UpdateService _updateService;
    private readonly string _currentVersion;
    private readonly HashSet<string> _notified = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public event Action<UpdateInfo>? UpdateAvailable;
    public event Action<string>? CheckFailed;

    public UpdateWatcher(UpdateService updateService, string currentVersion)
    {
        _updateService = updateService;
        _currentVersion = currentVersion;
    }

    public void Start(TimeSpan? initialDelay = null, TimeSpan? interval = null)
    {
        if (_loop is not null) return;
        var first = initialDelay ?? TimeSpan.FromSeconds(8);
        var every = interval ?? TimeSpan.FromHours(6);
        _loop = Task.Run(() => RunAsync(first, every));
    }

    private async Task RunAsync(TimeSpan initialDelay, TimeSpan interval)
    {
        try
        {
            await Task.Delay(initialDelay, _cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var result = await _updateService.CheckForUpdatesAsync(_currentVersion, _cts.Token).ConfigureAwait(false);
                if (result.IsUpdateAvailable && result.Latest is { } info && ShouldNotify(info, _notified))
                {
                    _notified.Add(info.Version);
                    UpdateAvailable?.Invoke(info);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException or IOException or System.Security.SecurityException)
            {
                CheckFailed?.Invoke(ex.Message);
            }

            try
            {
                await Task.Delay(interval, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public static bool ShouldNotify(UpdateInfo info, ISet<string> notifiedVersions)
        => !string.IsNullOrWhiteSpace(info.Version) && !notifiedVersions.Contains(info.Version);

    public void Dispose()
    {
        try { _cts.Cancel(); } catch (ObjectDisposedException) { }
        _cts.Dispose();
    }
}
