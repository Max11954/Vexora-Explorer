using Microsoft.Win32;

namespace VexoraExplorer.Services;

/// <summary>Bekannte Windows-Ordner und Pfadnormalisierung.</summary>
public static class SpecialPaths
{
    public const string ThisPc = "vexora://this-pc";
    public const string Network = "vexora://network";
    public const string RecycleBin = "shell:RecycleBinFolder";

    private const string DownloadsKnownFolderId = "{374DE290-123F-4565-9164-39C4925E467B}";

    public static string UserProfile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string Desktop => SafeFolder(Environment.SpecialFolder.DesktopDirectory, UserProfile);

    public static string Downloads
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");
                if (key?.GetValue(DownloadsKnownFolderId) is string raw && !string.IsNullOrWhiteSpace(raw))
                {
                    var expanded = Environment.ExpandEnvironmentVariables(raw);
                    if (Directory.Exists(expanded)) return expanded;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
            }

            var fallback = Path.Combine(UserProfile, "Downloads");
            return Directory.Exists(fallback) ? fallback : UserProfile;
        }
    }

    public static string Documents => SafeFolder(Environment.SpecialFolder.MyDocuments, UserProfile);
    public static string Pictures => SafeFolder(Environment.SpecialFolder.MyPictures, UserProfile);
    public static string Music => SafeFolder(Environment.SpecialFolder.MyMusic, UserProfile);
    public static string Videos => SafeFolder(Environment.SpecialFolder.MyVideos, UserProfile);

    public static bool IsPseudoPath(string? path)
        => !string.IsNullOrEmpty(path) &&
           (path.Equals(ThisPc, StringComparison.OrdinalIgnoreCase) || path.Equals(Network, StringComparison.OrdinalIgnoreCase));

    public static bool IsRecycleBin(string? path)
        => string.Equals(path, RecycleBin, StringComparison.OrdinalIgnoreCase);

    private static string SafeFolder(Environment.SpecialFolder folder, string fallback)
    {
        var value = Environment.GetFolderPath(folder);
        return string.IsNullOrWhiteSpace(value) || !Directory.Exists(value) ? fallback : value;
    }

    /// <summary>Wandelt Benutzereingaben in einen absoluten Windows-Pfad oder einen internen Pseudopfad um.</summary>
    public static string Resolve(string? raw, string? baseDirectory = null)
    {
        var text = (raw ?? string.Empty).Trim().Trim('"').Trim();
        if (text.Length == 0) throw new FileOperationException("Bitte geben Sie einen Pfad ein.");

        if (text.Equals(ThisPc, StringComparison.OrdinalIgnoreCase) || text.Equals("Dieser PC", StringComparison.OrdinalIgnoreCase)) return ThisPc;
        if (text.Equals(Network, StringComparison.OrdinalIgnoreCase) || text.Equals("Netzwerk", StringComparison.OrdinalIgnoreCase)) return Network;
        // "Dieser PC" / Start von Windows+E: Der Explorer uebergibt die CLSID als Argument.
        if (text.Equals("shell:MyComputerFolder", StringComparison.OrdinalIgnoreCase)
            || text.Equals("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", StringComparison.OrdinalIgnoreCase)
            || text.Equals("::{52205fd8-5dfb-447d-801a-d0b52f2e83e1}", StringComparison.OrdinalIgnoreCase)) return ThisPc;
        if (text.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || text.StartsWith("::{", StringComparison.Ordinal)) return text;
        if (text.StartsWith("vexora://", StringComparison.OrdinalIgnoreCase))
            throw new FileOperationException("Unbekannter interner Pfad.");

        text = Environment.ExpandEnvironmentVariables(text);
        if (text == "/") text = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        text = text.Replace('/', '\\');

        if (!Path.IsPathFullyQualified(text))
        {
            var root = baseDirectory is not null && !IsPseudoPath(baseDirectory) && !IsRecycleBin(baseDirectory)
                ? baseDirectory
                : UserProfile;
            text = Path.Combine(root, text);
        }

        text = Path.GetFullPath(text);
        return NormalizeDirectoryPath(text);
    }

    public static string NormalizeDirectoryPath(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full);
        if (!string.IsNullOrEmpty(root) && string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return root;
        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public static string GetParent(string path)
    {
        if (IsPseudoPath(path) || IsRecycleBin(path)) return ThisPc;
        var full = NormalizeDirectoryPath(path);
        var root = Path.GetPathRoot(full);
        if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return ThisPc;
        var parent = Directory.GetParent(full);
        return parent is null ? ThisPc : NormalizeDirectoryPath(parent.FullName);
    }

    public static string GetDisplayName(string path)
    {
        if (path.Equals(ThisPc, StringComparison.OrdinalIgnoreCase)) return "Dieser PC";
        if (path.Equals(Network, StringComparison.OrdinalIgnoreCase)) return "Netzwerk";
        if (IsRecycleBin(path)) return "Papierkorb";
        var full = NormalizeDirectoryPath(path);
        var root = Path.GetPathRoot(full);
        if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return full.TrimEnd('\\');
        var name = Path.GetFileName(full);
        return string.IsNullOrWhiteSpace(name) ? full : name;
    }

    public static List<(string Label, string Path, string Glyph, string Group)> GetQuickAccess()
    {
        return
        [
            ("Desktop", Desktop, "\uE7F4", "Schnellzugriff"),
            ("Downloads", Downloads, "\uE896", "Schnellzugriff"),
            ("Dokumente", Documents, "\uE8A5", "Schnellzugriff"),
            ("Bilder", Pictures, "\uEB9F", "Schnellzugriff"),
            ("Videos", Videos, "\uE714", "Schnellzugriff"),
            ("Musik", Music, "\uEC4F", "Schnellzugriff")
        ];
    }
}
