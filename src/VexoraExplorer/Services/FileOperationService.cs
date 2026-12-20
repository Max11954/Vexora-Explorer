using System.Diagnostics;
using System.Security;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Kopiert und verschiebt Dateien und Ordner asynchron, mit Fortschritt, Konfliktbehandlung und Abbruch.</summary>
public sealed class FileOperationService
{
    private const int BufferSize = 1024 * 1024;

    public async Task<OperationResult> CopyOrMoveAsync(
        IReadOnlyList<string> sources,
        string destinationDirectory,
        bool move,
        Func<string, string, ConflictAction> conflictResolver,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        return await Task.Run(() => RunCoreAsync(sources, destinationDirectory, move, conflictResolver, progress, cancellationToken));
    }

    private async Task<OperationResult> RunCoreAsync(
        IReadOnlyList<string> rawSources,
        string rawDestination,
        bool move,
        Func<string, string, ConflictAction> conflictResolver,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        var result = new OperationResult();
        var destination = SpecialPaths.NormalizeDirectoryPath(rawDestination);
        if (!Directory.Exists(destination))
        {
            throw new FileOperationException($"Der Zielordner „{destination}“ wurde nicht gefunden.");
        }

        var sources = new List<string>();
        foreach (var raw in rawSources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string source;
            try
            {
                source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                result.Errors.Add($"„{raw}“: Ungültiger Pfad.");
                continue;
            }

            if (!File.Exists(source) && !Directory.Exists(source))
            {
                result.Errors.Add($"„{Path.GetFileName(source)}“: Das Element wurde nicht gefunden.");
                continue;
            }

            if (move)
            {
                if (PathSafety.IsProtected(source))
                {
                    result.Errors.Add($"„{Path.GetFileName(source)}“: Geschützte Systemordner können nicht verschoben werden.");
                    continue;
                }
            }

            if (Directory.Exists(source) && IsSameOrSubPath(destination, source))
            {
                throw new FileOperationException($"„{Path.GetFileName(source)}“ kann nicht in sich selbst oder einen seiner Unterordner kopiert oder verschoben werden.");
            }

            sources.Add(source);
        }

        if (sources.Count == 0) return result;

        progress?.Report(new OperationProgress(string.Empty, 0, 0, 0, 0, 0, "Elemente werden analysiert…"));
        var (totalBytes, totalItems) = MeasureMany(sources, cancellationToken);
        var bytesDone = 0L;
        var itemsDone = 0;
        var stopwatch = Stopwatch.StartNew();
        var lastReport = -1000L;

        void Report(string current, string status, bool force = false)
        {
            if (progress is null) return;
            var now = stopwatch.ElapsedMilliseconds;
            if (!force && now - lastReport < 70) return;
            lastReport = now;
            var percent = totalBytes > 0
                ? Math.Min(99.5, bytesDone * 100d / totalBytes)
                : totalItems > 0 ? Math.Min(99.5, itemsDone * 100d / totalItems) : 0;
            progress.Report(new OperationProgress(current, bytesDone, totalBytes, itemsDone, totalItems, Math.Max(0, percent), status));
        }

        try
        {
            foreach (var source in sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(source);
                try
                {
                    var target = Path.Combine(destination, name);
                    if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                    {
                        if (move)
                        {
                            // Verschieben in denselben Ordner: nichts zu tun.
                            var skippedStats = MeasurePath(source, cancellationToken);
                            bytesDone += skippedStats.Bytes;
                            itemsDone += skippedStats.Items;
                            result.Skipped++;
                            Report(name, "Übersprungen (bereits am Ziel)", true);
                            continue;
                        }

                        // Kopieren in denselben Ordner erzeugt automatisch eine Kopie.
                        target = GetUniqueCopyPath(target, Directory.Exists(source));
                    }

                    await ProcessItemAsync(source, target, name).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is FileOperationException or IOException or UnauthorizedAccessException or SecurityException or NotSupportedException)
                {
                    result.Errors.Add($"„{name}“: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            result.Cancelled = true;
            progress?.Report(new OperationProgress(string.Empty, bytesDone, totalBytes, itemsDone, totalItems, totalBytes > 0 ? bytesDone * 100d / totalBytes : 0, "Vorgang abgebrochen"));
            return result;
        }

        progress?.Report(new OperationProgress(string.Empty, bytesDone, Math.Max(totalBytes, bytesDone), itemsDone, Math.Max(totalItems, itemsDone), 100,
            move ? "Verschieben abgeschlossen" : "Kopieren abgeschlossen"));
        return result;

        async Task ProcessItemAsync(string source, string target, string displayName)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isDirectory = Directory.Exists(source);

            if (isDirectory)
            {
                var isReparse = (File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0;

                if (Directory.Exists(target))
                {
                    // Zwei Ordner: "Ersetzen" bedeutet Zusammenführen, "Beide behalten" erzeugt einen neuen Ordner.
                    var action = conflictResolver(source, target);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (action == ConflictAction.Skip)
                    {
                        var stats = MeasurePath(source, cancellationToken);
                        bytesDone += stats.Bytes;
                        itemsDone += stats.Items;
                        result.Skipped++;
                        Report(displayName, "Übersprungen", true);
                        return;
                    }
                    if (action == ConflictAction.KeepBoth) target = GetUniqueCopyPath(target, isDirectory: true);
                }
                else if (File.Exists(target))
                {
                    var action = conflictResolver(source, target);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (action == ConflictAction.Skip)
                    {
                        var stats = MeasurePath(source, cancellationToken);
                        bytesDone += stats.Bytes;
                        itemsDone += stats.Items;
                        result.Skipped++;
                        Report(displayName, "Übersprungen", true);
                        return;
                    }
                    if (action == ConflictAction.KeepBoth) target = GetUniqueCopyPath(target, isDirectory: true);
                    else DeleteFileForReplace(target);
                }

                if (!Directory.Exists(target))
                {
                    Directory.CreateDirectory(target);
                }
                itemsDone++;
                Report(displayName, move ? "Ordner wird verschoben…" : "Ordner wird kopiert…", true);

                if (isReparse)
                {
                    // Verknüpfungen und Junctions werden nicht rekursiv verfolgt (Schutz vor Endlosschleifen).
                    bytesDone += 0;
                    if (move)
                    {
                        try { Directory.Delete(source, false); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                        {
                            result.Errors.Add($"„{displayName}“: Der Quellordner konnte nicht entfernt werden: {ex.Message}");
                        }
                    }
                    return;
                }

                IEnumerable<string> entries;
                try
                {
                    entries = Directory.EnumerateFileSystemEntries(source, "*", new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = false,
                        ReturnSpecialDirectories = false,
                        AttributesToSkip = 0
                    });
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                {
                    result.Errors.Add($"„{displayName}“: Inhalt konnte nicht gelesen werden: {ex.Message}");
                    return;
                }

                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await ProcessItemAsync(entry, Path.Combine(target, Path.GetFileName(entry)), displayName).ConfigureAwait(false);
                }

                if (move)
                {
                    try
                    {
                        var attrs = File.GetAttributes(source);
                        if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(source, attrs & ~FileAttributes.ReadOnly);
                        Directory.Delete(source, false);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                    {
                        result.Errors.Add($"„{displayName}“: Der Quellordner konnte nicht entfernt werden: {ex.Message}");
                    }
                }
                return;
            }

            // Datei
            long size;
            try
            {
                size = new FileInfo(source).Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                throw new FileOperationException("Die Dateigröße konnte nicht gelesen werden: " + ex.Message, ex);
            }

            if (Directory.Exists(target))
            {
                var action = conflictResolver(source, target);
                cancellationToken.ThrowIfCancellationRequested();
                if (action == ConflictAction.Skip)
                {
                    bytesDone += size;
                    itemsDone++;
                    result.Skipped++;
                    Report(displayName, "Übersprungen", true);
                    return;
                }
                if (action == ConflictAction.KeepBoth) target = GetUniqueCopyPath(target, isDirectory: false);
                else DeleteDirectoryForReplace(target);
            }
            else if (File.Exists(target))
            {
                if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                {
                    target = GetUniqueCopyPath(target, isDirectory: false);
                }
                else
                {
                    var action = conflictResolver(source, target);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (action == ConflictAction.Skip)
                    {
                        bytesDone += size;
                        itemsDone++;
                        result.Skipped++;
                        Report(displayName, "Übersprungen", true);
                        return;
                    }
                    if (action == ConflictAction.KeepBoth) target = GetUniqueCopyPath(target, isDirectory: false);
                    else DeleteFileForReplace(target);
                }
            }

            var sameVolume = string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(target), StringComparison.OrdinalIgnoreCase);
            if (move && sameVolume)
            {
                File.Move(source, target, true);
                bytesDone += size;
                itemsDone++;
                result.Moved++;
                Report(displayName, "Wird verschoben…", true);
                return;
            }

            var destinationDirectory = Path.GetDirectoryName(target)
                ?? throw new FileOperationException("Der Zielpfad ist ungültig.");
            Directory.CreateDirectory(destinationDirectory);

            await CopyFileWithProgressAsync(source, target, added =>
            {
                bytesDone += added;
                Report(displayName, move ? "Wird verschoben…" : "Wird kopiert…");
            }, cancellationToken).ConfigureAwait(false);

            // Der Byte-Fortschritt wurde bereits während des Kopierens addiert.
            itemsDone++;
            if (move)
            {
                DeleteReadOnlyAndFile(source);
                result.Moved++;
            }
            else
            {
                result.Copied++;
            }
            Report(displayName, move ? "Wird verschoben…" : "Wird kopiert…", true);
        }
    }

    private async Task CopyFileWithProgressAsync(string source, string target, Action<long> onBytes, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(target) ?? throw new FileOperationException("Der Zielpfad ist ungültig.");
        var temp = Path.Combine(directory, "." + Path.GetFileName(target) + "." + Guid.NewGuid().ToString("N")[..8] + ".vexora-tmp");
        try
        {
            await using (var sourceStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var targetStream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = await sourceStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await targetStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    onBytes(read);
                }
                await targetStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            try
            {
                File.SetLastWriteTime(temp, File.GetLastWriteTime(source));
                File.SetLastAccessTime(temp, File.GetLastAccessTime(source));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentOutOfRangeException)
            {
            }

            File.Move(temp, target, true);
        }
        finally
        {
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
            }
        }
    }

    private static void DeleteReadOnlyAndFile(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        File.Delete(path);
    }

    private static void DeleteFileForReplace(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        File.Delete(path);
    }

    private static void DeleteDirectoryForReplace(string path)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(path, "*", new EnumerationOptions
                 {
                     IgnoreInaccessible = false,
                     RecurseSubdirectories = false,
                     ReturnSpecialDirectories = false,
                     AttributesToSkip = 0
                 }))
        {
            if (Directory.Exists(entry))
            {
                var attrs = File.GetAttributes(entry);
                if ((attrs & FileAttributes.ReparsePoint) != 0) Directory.Delete(entry, false);
                else DeleteDirectoryForReplace(entry);
            }
            else
            {
                DeleteFileForReplace(entry);
            }
        }
        var directoryAttributes = File.GetAttributes(path);
        if ((directoryAttributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, directoryAttributes & ~FileAttributes.ReadOnly);
        Directory.Delete(path, false);
    }

    private static string GetUniqueCopyPath(string target, bool isDirectory)
    {
        var directory = Path.GetDirectoryName(target) ?? throw new FileOperationException("Der Zielpfad ist ungültig.");
        var name = Path.GetFileName(target);
        if (isDirectory)
        {
            return Path.Combine(directory, FileSystemService.GetUniqueName(directory, name, string.Empty, isFolder: true));
        }
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        return Path.Combine(directory, FileSystemService.GetUniqueName(directory, stem, extension, isFolder: false));
    }

    public static bool IsSameOrSubPath(string candidate, string parent)
    {
        var c = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        var p = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        return string.Equals(c, p, StringComparison.OrdinalIgnoreCase) ||
               c.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static (long Bytes, int Items) MeasureMany(IEnumerable<string> paths, CancellationToken cancellationToken = default)
    {
        long bytes = 0;
        int items = 0;
        foreach (var path in paths)
        {
            var stats = MeasurePath(path, cancellationToken);
            bytes += stats.Bytes;
            items += stats.Items;
        }
        return (bytes, items);
    }

    public static (long Bytes, int Items) MeasurePath(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            if (File.Exists(path))
            {
                return (new FileInfo(path).Length, 1);
            }
            if (!Directory.Exists(path)) return (0, 0);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return (0, 0);
        }

        long bytes = 0;
        int items = 1; // Der Ordner selbst.
        var stack = new Stack<string>();
        stack.Push(path);
        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = stack.Pop();
            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(current, "*", new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = false,
                    ReturnSpecialDirectories = false,
                    AttributesToSkip = 0
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                items++;
                try
                {
                    var attrs = File.GetAttributes(entry);
                    if ((attrs & FileAttributes.Directory) != 0)
                    {
                        if ((attrs & FileAttributes.ReparsePoint) == 0) stack.Push(entry);
                    }
                    else
                    {
                        bytes += new FileInfo(entry).Length;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
                {
                }
            }
        }
        return (bytes, items);
    }
}
