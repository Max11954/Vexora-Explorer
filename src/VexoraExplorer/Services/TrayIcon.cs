using System.Drawing;
using System.Windows.Forms;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Symbol im Windows-Infobereich (Taskleiste) mit Menü und Update-Benachrichtigungen.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Icon? _icon;
    private bool _disposed;

    public event Action? OpenRequested;
    public event Action? CheckUpdatesRequested;
    public event Action? ExitRequested;

    public TrayIcon()
    {
        _menu = new ContextMenuStrip();
        _menu.Items.Add("Vexora Explorer öffnen", null, (_, _) => OpenRequested?.Invoke());
        _menu.Items.Add("Nach Updates suchen", null, (_, _) => CheckUpdatesRequested?.Invoke());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Beenden", null, (_, _) => ExitRequested?.Invoke());

        _icon = TryLoadIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon ?? SystemIcons.Application,
            Text = "Vexora Explorer",
            Visible = true,
            ContextMenuStrip = _menu
        };
        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke();
        _notifyIcon.BalloonTipClicked += (_, _) => CheckUpdatesRequested?.Invoke();
    }

    private static Icon? TryLoadIcon()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
            {
                return Icon.ExtractAssociatedIcon(exe);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or System.ComponentModel.Win32Exception)
        {
        }
        return null;
    }

    /// <summary>Zeigt eine Windows-Benachrichtigung: Update verfügbar, Explorer öffnen, was neu ist.</summary>
    public void ShowUpdateNotification(UpdateInfo info)
    {
        var (title, body) = ReleaseNotes.BuildNotification(info);
        ShowBalloon(title, body);
    }

    /// <summary>Zeigt eine allgemeine Windows-Benachrichtigung über das Infobereich-Symbol.</summary>
    public void ShowInfo(string title, string body) => ShowBalloon(title, body);

    private void ShowBalloon(string title, string body)
    {
        if (_disposed) return;
        try
        {
            _notifyIcon.ShowBalloonTip(15000, title, body, ToolTipIcon.Info);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch (Exception)
        {
        }
        try
        {
            _menu.Dispose();
            _icon?.Dispose();
        }
        catch (Exception)
        {
        }
    }
}
