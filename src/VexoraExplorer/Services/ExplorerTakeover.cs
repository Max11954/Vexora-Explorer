using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace VexoraExplorer.Services;

/// <summary>
/// Übernimmt neu geöffnete Windows-Explorer-Fenster (z. B. über das angeheftete Taskleisten-Symbol,
/// Verknüpfungen oder Windows+E auf Builds, die den Tastatur-Hook nicht nutzen): Das Explorer-Fenster
/// wird geschlossen und Vexora Explorer öffnet denselben Ort. Papierkorb, Systemsteuerung und andere
/// Sonderorte bleiben beim Windows Explorer.
/// </summary>
public sealed class ExplorerTakeover : IDisposable
{
    private const uint EVENT_OBJECT_SHOW = 0x8002;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    private const uint WM_CLOSE = 0x0010;
    private const int FirstDelayMs = 350;
    private const int RetryDelayMs = 500;

    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private readonly Action<string> _openWindow;
    private readonly Dispatcher _dispatcher;
    private readonly WinEventDelegate _proc;
    private readonly HashSet<long> _seen = new();
    private IntPtr _hook;
    private bool _disposed;

    public ExplorerTakeover(Action<string> openWindow, Dispatcher dispatcher)
    {
        _openWindow = openWindow;
        _dispatcher = dispatcher;
        _proc = OnWinEvent;
    }

    public bool IsActive => _hook != IntPtr.Zero;

    public bool Start()
    {
        if (_disposed || _hook != IntPtr.Zero) return _hook != IntPtr.Zero;
        _hook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        return _hook != IntPtr.Zero;
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (hwnd == IntPtr.Zero || idObject != 0 || idChild != 0) return;
        if (!IsCabinetWindow(hwnd)) return;

        lock (_seen)
        {
            if (!_seen.Add(hwnd.ToInt64())) return;
            if (_seen.Count > 256) _seen.Clear();
        }

        _ = WaitAndHandleAsync(hwnd);
    }

    private static bool IsCabinetWindow(IntPtr hwnd)
    {
        try
        {
            var buffer = new StringBuilder(64);
            return GetClassName(hwnd, buffer, buffer.Capacity) > 0 && buffer.ToString() == "CabinetWClass";
        }
        catch (Exception)
        {
            return false;
        }
    }

    private async Task WaitAndHandleAsync(IntPtr hwnd)
    {
        try
        {
            await Task.Delay(FirstDelayMs).ConfigureAwait(false);
            if (_disposed) return;
            _ = _dispatcher.BeginInvoke(new Action(() => Handle(hwnd, 0)));
        }
        catch (Exception)
        {
        }
    }

    private async void Handle(IntPtr hwnd, int attempt)
    {
        if (_disposed) return;
        try
        {
            if (!IsWindow(hwnd) || !IsWindowVisible(hwnd)) return;

            var location = GetExplorerLocation(hwnd);
            if (location is null)
            {
                // Das Fenster ist noch nicht bereit (Pfad steht noch nicht fest): kurz warten und erneut versuchen.
                if (attempt < 3)
                {
                    await Task.Delay(RetryDelayMs);
                    Handle(hwnd, attempt + 1);
                }
                return;
            }

            var (url, name) = location.Value;
            var argument = MapLocationToArgument(url, name);
            if (argument is null)
            {
                AppLog.Write($"Explorer-Übernahme: Fenster '{url}' bleibt beim Windows Explorer.");
                return;
            }

            PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            AppLog.Write($"Explorer-Fenster übernommen: '{url}' -> Vexora Explorer ({argument}).");
            _openWindow(argument);
        }
        catch (Exception ex)
        {
            AppLog.Write("Explorer-Übernahme fehlgeschlagen: " + ex.Message);
        }
    }

    /// <summary>Liest Ort und Namen (URL, Anzeigename) eines Explorer-Fensters über die Shell-Fensterliste.</summary>
    private static (string Url, string Name)? GetExplorerLocation(IntPtr hwnd)
    {
        object? shell = null;
        try
        {
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type is null) return null;
            shell = Activator.CreateInstance(type);
            if (shell is null) return null;
            dynamic windows = ((dynamic)shell).Windows();
            int count = windows.Count;
            for (int i = 0; i < count; i++)
            {
                object? item = null;
                try
                {
                    item = windows.Item(i);
                    if (item is null) continue;
                    long windowHandle = Convert.ToInt64(((dynamic)item).HWND);
                    if (windowHandle != hwnd.ToInt64()) continue;
                    var url = (string?)((dynamic)item).LocationURL ?? string.Empty;
                    var name = (string?)((dynamic)item).LocationName ?? string.Empty;
                    return (url, name);
                }
                finally
                {
                    if (item is not null && Marshal.IsComObject(item)) Marshal.FinalReleaseComObject(item);
                }
            }
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
        }
        return null;
    }

    /// <summary>
    /// Wandelt den Ort eines Explorer-Fensters in ein Vexora-Argument um.
    /// Liefert null, wenn das Fenster beim Windows Explorer bleiben soll.
    /// </summary>
    public static string? MapLocationToArgument(string? locationUrl, string? locationName)
    {
        var url = (locationUrl ?? string.Empty).Trim();
        var name = (locationName ?? string.Empty).Trim();

        if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
            var path = uri.LocalPath;
            if (string.IsNullOrWhiteSpace(path)) return null;
            return SpecialPaths.NormalizeDirectoryPath(path);
        }

        if (url.Length == 0)
        {
            return IsThisPcName(name) ? "Dieser PC" : null;
        }

        var normalized = url.TrimEnd('/');
        if (normalized.Equals("shell:MyComputerFolder", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("shell:Home", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Home", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("::{52205FD8-5DFB-447D-801A-D0B52F2E83E1}", StringComparison.OrdinalIgnoreCase))
        {
            return "Dieser PC";
        }

        // Papierkorb, Systemsteuerung, Netzwerk, Apps und alle anderen Sonderorte bleiben beim Windows Explorer.
        return null;
    }

    private static bool IsThisPcName(string name)
        => name.Equals("Dieser PC", StringComparison.OrdinalIgnoreCase)
           || name.Equals("This PC", StringComparison.OrdinalIgnoreCase)
           || name.Equals("Computer", StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hook != IntPtr.Zero)
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
