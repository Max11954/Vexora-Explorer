using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VexoraExplorer.Services;

/// <summary>Öffnet Dateien und Ordner mit den unter Windows registrierten Standardprogrammen.</summary>
public sealed class ShellService
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SHObjectProperties(IntPtr hwnd, uint objectType, string objectName, string? propertyPage);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int ShellExecute(IntPtr hwnd, string? operation, string file, string? parameters, string? directory, int showCommand);

    public void OpenWithDefaultProgram(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            throw new FileOperationException("Das Element wurde nicht gefunden. Es wurde möglicherweise verschoben oder gelöscht.");
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            throw new FileOperationException($"„{Path.GetFileName(path)}“ konnte nicht geöffnet werden: {ex.Message}", ex);
        }
    }

    public void OpenInWindowsExplorer(string path)
    {
        var args = Directory.Exists(path) ? $"\"{path}\"" : $"/select,\"{path}\"";
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new FileOperationException("Der Windows Explorer konnte nicht geöffnet werden: " + ex.Message, ex);
        }
    }

    public void OpenShellFolder(string shellFolder)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", shellFolder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new FileOperationException("Der Windows Explorer konnte nicht geöffnet werden: " + ex.Message, ex);
        }
    }

    public void OpenRecycleBin()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", SpecialPaths.RecycleBin) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new FileOperationException("Der Papierkorb konnte nicht geöffnet werden: " + ex.Message, ex);
        }
    }

    public void OpenTerminal(string directory)
    {
        try
        {
            Process.Start(new ProcessStartInfo("wt.exe", $"-d \"{directory}\"") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", $"/K cd /d \"{directory}\"") { UseShellExecute = true })?.Dispose();
            }
            catch (Exception inner) when (inner is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                throw new FileOperationException("Es konnte kein Terminal geöffnet werden: " + inner.Message, inner);
            }
        }
    }

    public void OpenNewWindow(string? path = null)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
        {
            throw new FileOperationException("Das Programm kann kein neues Fenster öffnen.");
        }
        var args = string.IsNullOrWhiteSpace(path) ? string.Empty : $"\"{path}\"";
        try
        {
            Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new FileOperationException("Ein neues Fenster konnte nicht geöffnet werden: " + ex.Message, ex);
        }
    }

    public void ShowWindowsProperties(IntPtr ownerHandle, string path)
    {
        var ok = SHObjectProperties(ownerHandle, 2 /* SHOP_FILEPATH */, path, null);
        if (!ok)
        {
            var code = Marshal.GetLastWin32Error();
            throw new FileOperationException($"Die Windows-Eigenschaften konnten nicht geöffnet werden (Fehler {code}).");
        }
    }
}
