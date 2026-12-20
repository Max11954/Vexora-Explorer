using Microsoft.Win32;

namespace VexoraExplorer.Services;

/// <summary>Prüft lesend, ob Vexora Explorer als Windows-Explorer-Ersatz eingetragen ist.</summary>
public static class ExplorerIntegration
{
    private const string FolderOpenCommandKey = @"Software\Classes\Folder\shell\open\command";
    private const string WinECommandKey = @"Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command";
    private const string ExeName = "VexoraExplorer.exe";

    public static bool IsReplacementActive()
    {
        try
        {
            return CommandPointsToVexora(FolderOpenCommandKey) || CommandPointsToVexora(WinECommandKey);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static bool CommandPointsToVexora(string subKey)
    {
        using var key = Registry.CurrentUser.OpenSubKey(subKey);
        return key?.GetValue(string.Empty) is string value
               && value.Contains(ExeName, StringComparison.OrdinalIgnoreCase);
    }
}
