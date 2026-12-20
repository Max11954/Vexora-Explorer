using System.Diagnostics;
using System.Runtime.InteropServices;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

public sealed record SearchOutcome(int Count, bool LimitReached);

public sealed record FolderStats(long SizeBytes, int Files, int Folders);

/// <summary>Auflisten, Suchen, Erstellen, Umbenennen und Löschen von Dateien und Ordnern.</summary>
public sealed class FileSystemService
{
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".mpg", ".mpeg", ".flv", ".3gp" };

    private static readonly HashSet<string> MusicExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".wma", ".opus", ".aiff", ".mid" };

    public Task<List<FileSystemItem>> GetDrivesAsync(bool networkOnly = false, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => GetDrives(networkOnly, cancellationToken), cancellationToken);
    }

    public List<FileSystemItem> GetDrives(bool networkOnly = false, CancellationToken cancellationToken = default)
    {
        var result = new List<FileSystemItem>();
        DriveInfo[] drives;
        try
        {
            drives = DriveInfo.GetDrives();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return result;
        }

        foreach (var drive in drives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var type = drive.DriveType;
                if (networkOnly && type != DriveType.Network) continue;
                if (!networkOnly && type == DriveType.NoRootDirectory) continue;
                if (type == DriveType.CDRom && !drive.IsReady) continue;

                var root = drive.RootDirectory.FullName;
                var isReady = drive.IsReady;
                var label = string.Empty;
                var format = string.Empty;
                long total = 0, free = 0;
                if (isReady)
                {
                    try
                    {
                        label = drive.VolumeLabel;
                        format = drive.DriveFormat;
                        total = drive.TotalSize;
                        free = drive.AvailableFreeSpace;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        isReady = false;
                    }
                }

                var typeLabel = type switch
                {
                    DriveType.Fixed => "Lokaler Datenträger",
                    DriveType.Removable => "Wechseldatenträger",
                    DriveType.Network => "Netzlaufwerk",
                    DriveType.CDRom => "CD-Laufwerk",
                    DriveType.Ram => "RAM-Laufwerk",
                    _ => "Laufwerk"
                };
                var letter = root.TrimEnd('\\');
                result.Add(new FileSystemItem
                {
                    FullPath = root,
                    Name = letter,
                    DisplayName = !isReady ? $"{typeLabel} ({letter})" : string.IsNullOrWhiteSpace(label) ? $"{typeLabel} ({letter})" : $"{label} ({letter})",
                    IsFolder = true,
                    IsDrive = true,
                    IsNetworkDrive = type == DriveType.Network,
                    Glyph = type == DriveType.Network ? "\uE968" : "\uEDA2",
                    GlyphBrush = FileSystemItem.CreateFrozenBrush(0x60, 0xA5, 0xFA),
                    TypeName = typeLabel,
                    DriveLabel = label,
                    DriveFormat = format,
                    TotalSize = total,
                    FreeSpace = free,
                    Modified = DateTime.MinValue,
                    ParentPath = SpecialPaths.ThisPc
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
            }
        }

        return result.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Lädt einen Ordner asynchron und meldet Ergebnisse in Batches, damit die Oberfläche flüssig bleibt.</summary>
    public Task<List<FileSystemItem>> LoadDirectoryAsync(
        string path,
        bool showHidden,
        bool showExtensions,
        IProgress<IReadOnlyList<FileSystemItem>>? batchProgress,
        CancellationToken cancellationToken)
    {
        return Task.Run(() => LoadDirectoryCore(path, showHidden, showExtensions, batchProgress, cancellationToken), cancellationToken);
    }

    private static List<FileSystemItem> LoadDirectoryCore(
        string path,
        bool showHidden,
        bool showExtensions,
        IProgress<IReadOnlyList<FileSystemItem>>? batchProgress,
        CancellationToken cancellationToken)
    {
        var all = new List<FileSystemItem>();
        if (!Directory.Exists(path))
        {
            throw new FileOperationException($"Der Ordner „{path}“ wurde nicht gefunden.");
        }

        var options = CreateEnumerationOptions(showHidden, recurse: false);
        var batchSize = 128;
        var batch = new List<FileSystemItem>(batchSize);
        try
        {
            var directory = new DirectoryInfo(path);
            foreach (var info in directory.EnumerateFileSystemInfos("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var item = TryBuildItem(info, showExtensions);
                if (item is null) continue;
                batch.Add(item);
                all.Add(item);
                if (batch.Count >= batchSize)
                {
                    batchProgress?.Report(batch);
                    batch = new List<FileSystemItem>(512);
                    batchSize = 512;
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            throw new FileOperationException($"Der Ordner „{path}“ kann nicht geöffnet werden. Zugriff verweigert oder Datenträger nicht verfügbar.", ex);
        }

        if (batch.Count > 0) batchProgress?.Report(batch);
        return all;
    }

    private static EnumerationOptions CreateEnumerationOptions(bool showHidden, bool recurse)
    {
        return new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = recurse,
            ReturnSpecialDirectories = false,
            AttributesToSkip = showHidden ? 0 : FileAttributes.Hidden | FileAttributes.System,
            MatchCasing = MatchCasing.PlatformDefault,
            MatchType = MatchType.Simple
        };
    }

    public static FileSystemItem? TryBuildItem(FileSystemInfo info, bool showExtensions)
    {
        try
        {
            var attributes = info.Attributes;
            var isFolder = (attributes & FileAttributes.Directory) != 0;
            var extension = isFolder ? string.Empty : info.Extension;
            long size = 0;
            if (!isFolder && info is FileInfo fileInfo) size = fileInfo.Length;

            var fullPath = info.FullName;
            return new FileSystemItem
            {
                FullPath = fullPath,
                Name = info.Name,
                DisplayName = GetDisplayName(info.Name, isFolder, showExtensions),
                IsFolder = isFolder,
                IsHidden = (attributes & FileAttributes.Hidden) != 0,
                IsProtected = PathSafety.IsProtected(fullPath),
                Attributes = attributes,
                Extension = extension,
                SizeBytes = size,
                Created = info.CreationTime,
                Modified = info.LastWriteTime,
                Accessed = info.LastAccessTime,
                TypeName = FileFormatting.GetTypeName(extension, isFolder),
                Glyph = isFolder ? "\uE8B7" : "\uE7C3",
                ParentPath = Path.GetDirectoryName(fullPath.TrimEnd(Path.DirectorySeparatorChar)) ?? string.Empty
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        {
            return null;
        }
    }

    public static string GetDisplayName(string name, bool isFolder, bool showExtensions)
    {
        if (isFolder || showExtensions) return name;
        var extension = Path.GetExtension(name);
        if (string.IsNullOrEmpty(extension)) return name;
        var without = name[..^extension.Length];
        return string.IsNullOrEmpty(without) ? name : without;
    }

    public Task<SearchOutcome> SearchAsync(
        string root,
        SearchQuery query,
        bool showHidden,
        bool showExtensions,
        IProgress<IReadOnlyList<FileSystemItem>>? batchProgress,
        CancellationToken cancellationToken)
    {
        return Task.Run(() => SearchCore(root, query, showHidden, showExtensions, batchProgress, cancellationToken), cancellationToken);
    }

    private static SearchOutcome SearchCore(
        string root,
        SearchQuery query,
        bool showHidden,
        bool showExtensions,
        IProgress<IReadOnlyList<FileSystemItem>>? batchProgress,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(root)) throw new FileOperationException($"Der Suchordner „{root}“ wurde nicht gefunden.");

        var (nameTerms, extensionTerms) = ParseSearchText(query.Text);
        var options = CreateEnumerationOptions(showHidden, query.IncludeSubfolders);
        var results = new List<FileSystemItem>();
        var found = 0;
        var limitReached = false;
        var now = DateTime.Now;
        var today = now.Date;
        var batch = new List<FileSystemItem>(64);
        var stopwatch = Stopwatch.StartNew();
        var lastReport = 0L;

        try
        {
            var directory = new DirectoryInfo(root);
            foreach (var info in directory.EnumerateFileSystemInfos("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Matches(info, showExtensions, query, nameTerms, extensionTerms, now, today)) continue;

                var item = TryBuildItem(info, showExtensions);
                if (item is null) continue;
                results.Add(item);
                batch.Add(item);
                found++;
                if (found >= query.MaxResults)
                {
                    limitReached = true;
                    break;
                }

                if (batch.Count >= 64 || (batch.Count > 0 && stopwatch.ElapsedMilliseconds - lastReport > 140))
                {
                    batchProgress?.Report(batch);
                    batch = new List<FileSystemItem>(64);
                    lastReport = stopwatch.ElapsedMilliseconds;
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            throw new FileOperationException($"Die Suche in „{root}“ konnte nicht gestartet werden. Zugriff verweigert oder Datenträger nicht verfügbar.", ex);
        }

        if (batch.Count > 0) batchProgress?.Report(batch);
        return new SearchOutcome(found, limitReached);
    }

    public static (List<string> NameTerms, List<string> ExtensionTerms) ParseSearchText(string? text)
    {
        var nameTerms = new List<string>();
        var extensionTerms = new List<string>();
        foreach (var raw in (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var token = raw.Trim('"').Trim();
            if (token.Length == 0 || token == "*" || token == ".") continue;
            if (token.StartsWith("ext:", StringComparison.OrdinalIgnoreCase))
            {
                var ext = token[4..].Trim().TrimStart('*', '.').TrimEnd(';', ',');
                if (ext.Length > 0) extensionTerms.Add(ext);
            }
            else if (token.StartsWith("*.", StringComparison.Ordinal))
            {
                var ext = token[2..].TrimEnd(';', ',');
                if (ext.Length > 0) extensionTerms.Add(ext);
            }
            else if (token.Length > 1 && token[0] == '.' && token.IndexOfAny(['*', '?', '\\', '/']) < 0 && token.LastIndexOf('.') == 0)
            {
                extensionTerms.Add(token[1..]);
            }
            else
            {
                nameTerms.Add(token);
            }
        }
        return (nameTerms, extensionTerms);
    }

    private static bool Matches(
        FileSystemInfo info,
        bool showExtensions,
        SearchQuery query,
        List<string> nameTerms,
        List<string> extensionTerms,
        DateTime now,
        DateTime today)
    {
        var isFolder = (info.Attributes & FileAttributes.Directory) != 0;
        var name = info.Name;
        var extension = isFolder ? string.Empty : info.Extension;

        if (extensionTerms.Count > 0)
        {
            if (isFolder) return false;
            var ext = extension.TrimStart('.');
            if (!extensionTerms.Any(term => string.Equals(ext, term, StringComparison.OrdinalIgnoreCase))) return false;
        }

        foreach (var term in nameTerms)
        {
            if (name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) return false;
        }

        if (!MatchesKind(isFolder, extension, query.Kind)) return false;

        if (query.Date != SearchDateFilter.Any)
        {
            DateTime modified;
            try { modified = info.LastWriteTime; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
            var ok = query.Date switch
            {
                SearchDateFilter.Today => modified >= today,
                SearchDateFilter.Last7Days => modified >= now.AddDays(-7),
                SearchDateFilter.Last30Days => modified >= now.AddDays(-30),
                _ => true
            };
            if (!ok) return false;
        }

        if (query.Size != SearchSizeFilter.Any)
        {
            if (isFolder || info is not FileInfo fileInfo) return false;
            long size;
            try { size = fileInfo.Length; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
            const long oneMb = 1024L * 1024L;
            var ok = query.Size switch
            {
                SearchSizeFilter.SmallerThan1Mb => size < oneMb,
                SearchSizeFilter.Between1And100Mb => size >= oneMb && size <= 100 * oneMb,
                SearchSizeFilter.LargerThan100Mb => size > 100 * oneMb,
                _ => true
            };
            if (!ok) return false;
        }

        return true;
    }

    private static bool MatchesKind(bool isFolder, string extension, SearchKindFilter kind)
    {
        return kind switch
        {
            SearchKindFilter.All => true,
            SearchKindFilter.Folders => isFolder,
            SearchKindFilter.Documents => !isFolder && (FileFormatting.DocumentExtensions.Contains(extension) || FileFormatting.TextExtensions.Contains(extension)),
            SearchKindFilter.Images => !isFolder && FileFormatting.ImageExtensions.Contains(extension),
            SearchKindFilter.Videos => !isFolder && VideoExtensions.Contains(extension),
            SearchKindFilter.Music => !isFolder && MusicExtensions.Contains(extension),
            SearchKindFilter.Archives => !isFolder && FileFormatting.ArchiveExtensions.Contains(extension),
            _ => true
        };
    }

    public static string ValidateName(string? rawName)
    {
        var name = (rawName ?? string.Empty).Trim();
        if (name.Length == 0) throw new FileOperationException("Der Name darf nicht leer sein.");
        if (name is "." or "..") throw new FileOperationException("Dieser Name ist nicht zulässig.");
        if (name.EndsWith('.') || name.EndsWith(' ')) throw new FileOperationException("Ein Name darf nicht mit einem Punkt oder Leerzeichen enden.");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new FileOperationException("Der Name enthält Zeichen, die unter Windows nicht zulässig sind (z. B. \\ / : * ? \" < > |).");
        if (name.Length > 255) throw new FileOperationException("Der Name ist zu lang (maximal 255 Zeichen).");

        var stem = name.Split('.')[0].TrimEnd();
        var reserved = new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
        if (reserved.Contains(stem, StringComparer.OrdinalIgnoreCase))
            throw new FileOperationException($"„{name}“ ist ein reservierter Gerätename und nicht zulässig.");
        return name;
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public static string GetUniqueName(string directory, string baseName, string extension, bool isFolder)
    {
        for (var i = 1; i < 100000; i++)
        {
            var candidate = i == 1 ? baseName + extension : $"{baseName} ({i}){extension}";
            if (!Exists(Path.Combine(directory, candidate))) return candidate;
        }
        return $"{baseName} ({DateTime.Now:HHmmssfff}){extension}";
    }

    public Task<string> CreateDirectoryAsync(string parent, string name)
        => Task.Run(() => CreateDirectoryCore(parent, name));

    private static string CreateDirectoryCore(string parent, string name)
    {
        if (PathSafety.IsProtected(parent)) throw new FileOperationException("In geschützten Systemordnern können keine neuen Elemente erstellt werden.");
        var valid = ValidateName(name);
        var target = Path.Combine(parent, valid);
        if (Exists(target)) throw new FileOperationException($"„{valid}“ existiert bereits in diesem Ordner.");
        try
        {
            Directory.CreateDirectory(target);
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new FileOperationException($"Der Ordner „{valid}“ konnte nicht erstellt werden: {ex.Message}", ex);
        }
    }

    public Task<string> CreateFileAsync(string parent, string name)
        => Task.Run(() => CreateFileCore(parent, name));

    private static string CreateFileCore(string parent, string name)
    {
        if (PathSafety.IsProtected(parent)) throw new FileOperationException("In geschützten Systemordnern können keine neuen Dateien erstellt werden.");
        var valid = ValidateName(name);
        var target = Path.Combine(parent, valid);
        if (Exists(target)) throw new FileOperationException($"„{valid}“ existiert bereits in diesem Ordner.");
        try
        {
            using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new FileOperationException($"Die Datei „{valid}“ konnte nicht erstellt werden: {ex.Message}", ex);
        }
    }

    public Task<string> RenameAsync(string path, string newName)
        => Task.Run(() => RenameCore(path, newName));

    private static string RenameCore(string path, string newName)
    {
        PathSafety.ThrowIfProtected(path, "umbenannt");
        var valid = ValidateName(newName);
        var parent = Path.GetDirectoryName(path.TrimEnd(Path.DirectorySeparatorChar))
                     ?? throw new FileOperationException("Das Element kann nicht umbenannt werden.");
        var target = Path.Combine(parent, valid);
        if (string.Equals(path, target, StringComparison.OrdinalIgnoreCase)) return target;
        if (Exists(target)) throw new FileOperationException($"„{valid}“ existiert bereits in diesem Ordner.");
        if (PathSafety.IsProtected(parent)) throw new FileOperationException("Elemente in geschützten Systemordnern können nicht umbenannt werden.");

        try
        {
            if (Directory.Exists(path)) Directory.Move(path, target);
            else if (File.Exists(path)) File.Move(path, target);
            else throw new FileOperationException("Das Element wurde nicht gefunden. Es wurde möglicherweise verschoben oder gelöscht.");
            return target;
        }
        catch (FileOperationException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new FileOperationException($"„{Path.GetFileName(path)}“ konnte nicht in „{valid}“ umbenannt werden: {ex.Message}", ex);
        }
    }

    public Task<FolderStats> GetFolderStatsAsync(string path, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            long size = 0;
            int files = 0, folders = 0;
            var stack = new Stack<string>();
            stack.Push(path);
            while (stack.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var current = stack.Pop();
                IEnumerable<string> entries;
                try
                {
                    entries = Directory.EnumerateFileSystemEntries(current, "*", CreateEnumerationOptions(showHidden: true, recurse: false));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    continue;
                }

                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var attributes = File.GetAttributes(entry);
                        if ((attributes & FileAttributes.Directory) != 0)
                        {
                            folders++;
                            if ((attributes & FileAttributes.ReparsePoint) == 0) stack.Push(entry);
                        }
                        else
                        {
                            files++;
                            size += new FileInfo(entry).Length;
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                    {
                    }
                }
            }
            return new FolderStats(size, files, folders);
        }, cancellationToken);
    }

    // ---------------------------------------------------------------------
    // Löschen (Papierkorb oder endgültig)
    // ---------------------------------------------------------------------

    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOERRORUI = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    public Task<OperationResult> DeleteAsync(
        IReadOnlyList<string> paths,
        bool permanent,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var result = new OperationResult();
            var total = paths.Count;
            for (var i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = paths[i];
                var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                progress?.Report(new OperationProgress(name, 0, 0, i, total, total > 0 ? i * 100d / total : 0, permanent ? "Wird endgültig gelöscht…" : "Wird in den Papierkorb verschoben…"));
                try
                {
                    PathSafety.ThrowIfProtected(path, "gelöscht");
                    if (!Exists(path)) throw new FileOperationException("Das Element wurde nicht gefunden.");
                    if (permanent) DeletePermanently(path, cancellationToken);
                    else Recycle(path);
                    result.Deleted++;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is FileOperationException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    result.Errors.Add($"„{name}“: {ex.Message}");
                }
            }
            progress?.Report(new OperationProgress(string.Empty, 0, 0, total, total, 100, "Fertig"));
            return result;
        }, cancellationToken);
    }

    private static void Recycle(string path)
    {
        var operation = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = path + "\0",
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT
        };
        var code = SHFileOperation(ref operation);
        if (code == 0 && operation.fAnyOperationsAborted == 0) return;
        if (operation.fAnyOperationsAborted != 0 || code == 0x71) throw new FileOperationException("Der Vorgang wurde abgebrochen.");

        var message = code switch
        {
            0x7C => "Zugriff verweigert. Möglicherweise ist die Datei schreibgeschützt oder geöffnet.",
            0x78 => "Die Datei wird gerade von einem anderen Programm verwendet.",
            0x20 => "Der Pfad wurde nicht gefunden.",
            0x21 => "Der Pfad ist ungültig.",
            0x7B => "Der Dateiname ist ungültig.",
            _ => $"Windows meldet Fehler 0x{code:X}."
        };
        throw new FileOperationException("Element konnte nicht in den Papierkorb verschoben werden. " + message + " Sie können es stattdessen endgültig löschen (Umschalttaste + Entf).");
    }

    private static void DeletePermanently(string path, CancellationToken cancellationToken)
    {
        if (Directory.Exists(path))
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                Directory.Delete(path, false);
                return;
            }

            foreach (var entry in Directory.EnumerateFileSystemEntries(path, "*", CreateEnumerationOptions(showHidden: true, recurse: false)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                DeletePermanently(entry, cancellationToken);
            }
            File.SetAttributes(path, FileAttributes.Directory);
            Directory.Delete(path, false);
        }
        else if (File.Exists(path))
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            File.Delete(path);
        }
        else
        {
            throw new FileOperationException("Das Element wurde nicht gefunden.");
        }
    }
}
