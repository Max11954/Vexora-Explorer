namespace VexoraExplorer.Services;

/// <summary>Schützt kritische Systemordner vor Löschen, Umbenennen und Verschieben.</summary>
public static class PathSafety
{
    private static readonly Lazy<string[]> CriticalRoots = new(BuildCriticalRoots, LazyThreadSafetyMode.ExecutionAndPublication);

    private static string[] BuildCriticalRoots()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var profile = SpecialPaths.UserProfile;
        var usersRoot = string.IsNullOrWhiteSpace(profile) ? null : Directory.GetParent(profile)?.FullName;

        foreach (var value in new[] { windows, system, programFiles, programFilesX86, programData, profile, usersRoot })
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            try
            {
                roots.Add(SpecialPaths.NormalizeDirectoryPath(value));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
            }
        }

        if (!string.IsNullOrWhiteSpace(windows))
        {
            foreach (var name in new[] { "SysWOW64", "WinSxS", "Boot", "Recovery", "System Volume Information", "$Recycle.Bin" })
            {
                roots.Add(SpecialPaths.NormalizeDirectoryPath(Path.Combine(windows, name)));
            }
        }

        var systemDrive = Path.GetPathRoot(system);
        if (!string.IsNullOrWhiteSpace(systemDrive))
        {
            foreach (var name in new[] { "Boot", "Recovery", "System Volume Information", "$Recycle.Bin" })
            {
                roots.Add(SpecialPaths.NormalizeDirectoryPath(Path.Combine(systemDrive, name)));
            }
        }

        return roots.Where(r => !string.IsNullOrWhiteSpace(r)).ToArray();
    }

    /// <summary>True für Laufwerkswurzeln und geschützte Systemordner (inklusive Unterordner).</summary>
    public static bool IsProtected(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || SpecialPaths.IsPseudoPath(path) || SpecialPaths.IsRecycleBin(path)) return false;

        string full;
        try
        {
            full = SpecialPaths.NormalizeDirectoryPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return true;
        }

        var root = Path.GetPathRoot(full);
        if (!string.IsNullOrWhiteSpace(root))
        {
            var normalizedRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), normalizedRoot, StringComparison.OrdinalIgnoreCase)) return true;
        }

        foreach (var critical in CriticalRoots.Value)
        {
            if (string.Equals(full, critical, StringComparison.OrdinalIgnoreCase)) return true;
            if (full.StartsWith(critical + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                // Unterordner von Windows, Program Files und ProgramData sind vollständig geschützt.
                // Beim Benutzerprofil und Users-Stamm sind nur die Stammordner selbst geschützt.
                var profile = SpecialPaths.UserProfile;
                var usersRoot = string.IsNullOrWhiteSpace(profile) ? null : Directory.GetParent(profile)?.FullName;
                if (EqualsNoCase(critical, profile) || EqualsNoCase(critical, usersRoot)) continue;
                return true;
            }
        }

        return false;
    }

    public static void ThrowIfProtected(string path, string action)
    {
        if (IsProtected(path))
        {
            throw new FileOperationException($"„{SpecialPaths.GetDisplayName(path)}“ ist ein geschützter Systemordner und kann nicht {action} werden.");
        }
    }

    private static bool EqualsNoCase(string a, string? b) => b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
