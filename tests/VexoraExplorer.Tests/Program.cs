using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.Tests;

internal static class Program
{
    private static int _passed;
    private static readonly List<string> Failures = [];

    private static async Task<int> Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("Vexora Explorer – Diensttests");
        Console.WriteLine("==============================");

        var root = Path.Combine(Path.GetTempPath(), "VexoraTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            TestPathSafety(root);
            TestSpecialPaths(root);
            await TestFileSystemService(root);
            await TestFileOperationService(root);
            TestSorter();
            TestSettingsService(root);
            await TestUpdateService(root);
            TestReleaseNotes();
            await TestUpdateWatcher(root);
            TestExplorerTakeover();
        }
        catch (Exception ex)
        {
            Failures.Add("Unerwarteter Testabbruch: " + ex);
            Console.WriteLine("UNERWARTETER ABBRUCH: " + ex);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        Console.WriteLine();
        Console.WriteLine($"Ergebnis: {_passed} bestanden, {Failures.Count} fehlgeschlagen.");
        foreach (var failure in Failures) Console.WriteLine("  FEHLER: " + failure);
        return Failures.Count == 0 ? 0 : 1;
    }

    private static void Section(string name) => Console.WriteLine("-- " + name);

    private static void Check(bool condition, string name)
    {
        if (condition)
        {
            _passed++;
            return;
        }
        Failures.Add(name);
        Console.WriteLine("   FAIL: " + name);
    }

    private static async Task CheckThrowsAsync<T>(Func<Task> action, string name) where T : Exception
    {
        try
        {
            await action();
            Failures.Add(name + " (keine Ausnahme)");
            Console.WriteLine("   FAIL: " + name + " (keine Ausnahme)");
        }
        catch (T)
        {
            _passed++;
        }
        catch (Exception ex)
        {
            Failures.Add($"{name} (falscher Ausnahmetyp {ex.GetType().Name})");
            Console.WriteLine($"   FAIL: {name} (falscher Ausnahmetyp {ex.GetType().Name})");
        }
    }

    private static void CheckThrows<T>(Action action, string name) where T : Exception
    {
        try
        {
            action();
            Failures.Add(name + " (keine Ausnahme)");
            Console.WriteLine("   FAIL: " + name + " (keine Ausnahme)");
        }
        catch (T)
        {
            _passed++;
        }
        catch (Exception ex)
        {
            Failures.Add($"{name} (falscher Ausnahmetyp {ex.GetType().Name})");
            Console.WriteLine($"   FAIL: {name} (falscher Ausnahmetyp {ex.GetType().Name})");
        }
    }

    private static void SetHidden(string path)
    {
        var attrs = File.GetAttributes(path);
        File.SetAttributes(path, attrs | FileAttributes.Hidden);
    }

    // ------------------------------------------------------------------
    private static void TestPathSafety(string root)
    {
        Section("PathSafety");
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Check(PathSafety.IsProtected(@"C:\"), "Laufwerkswurzel C:\\ ist geschützt");
        Check(PathSafety.IsProtected(windows), "Windows-Ordner ist geschützt");
        Check(PathSafety.IsProtected(Path.Combine(windows, "System32", "kernel32.dll")), "Unterordner von Windows ist geschützt");
        Check(PathSafety.IsProtected(Path.Combine(programFiles, "Test")), "Program Files ist geschützt");
        Check(PathSafety.IsProtected(SpecialPaths.UserProfile), "Benutzerprofil-Stamm ist geschützt");
        Check(!PathSafety.IsProtected(root), "Testordner ist nicht geschützt");
        Check(!PathSafety.IsProtected(null), "null ist nicht geschützt");
        Check(!PathSafety.IsProtected(SpecialPaths.ThisPc), "Pseudopfad ist nicht geschützt");
        CheckThrows<FileOperationException>(() => PathSafety.ThrowIfProtected(windows, "gelöscht"), "ThrowIfProtected wirft bei Windows");
        var protectedMarker = true;
        try { PathSafety.ThrowIfProtected(root, "gelöscht"); protectedMarker = false; } catch (FileOperationException) { }
        Check(!protectedMarker, "ThrowIfProtected erlaubt Testordner");
    }

    // ------------------------------------------------------------------
    private static void TestSpecialPaths(string root)
    {
        Section("SpecialPaths");
        Check(SpecialPaths.Resolve("sub\\ordner\\", root) == Path.Combine(root, "sub", "ordner"), "Resolve: relativer Pfad mit Basisfolder");
        Check(SpecialPaths.Resolve($"  \"{root}\"  ") == root, "Resolve: Anführungszeichen und Leerzeichen");
        Check(SpecialPaths.Resolve("Dieser PC") == SpecialPaths.ThisPc, "Resolve: Dieser PC");
        Check(SpecialPaths.Resolve("shell:MyComputerFolder") == SpecialPaths.ThisPc, "Resolve: shell:MyComputerFolder wird zu Dieser PC");
        Check(SpecialPaths.Resolve("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}") == SpecialPaths.ThisPc, "Resolve: Dieser-PC-CLSID wird zu Dieser PC");
        Check(SpecialPaths.Resolve("::{52205fd8-5dfb-447d-801a-d0b52f2e83e1}") == SpecialPaths.ThisPc, "Resolve: Windows+E-CLSID wird zu Dieser PC");
        Check(SpecialPaths.Resolve("::{645FF040-5081-101B-9F08-00AA002F954E}") == "::{645FF040-5081-101B-9F08-00AA002F954E}", "Resolve: unbekannte CLSID bleibt unveraendert");
        Check(SpecialPaths.Resolve("Netzwerk") == SpecialPaths.Network, "Resolve: Netzwerk");
        Check(SpecialPaths.GetDisplayName(SpecialPaths.ThisPc) == "Dieser PC", "GetDisplayName: Dieser PC");
        Check(SpecialPaths.GetDisplayName(SpecialPaths.RecycleBin) == "Papierkorb", "GetDisplayName: Papierkorb");
        Check(SpecialPaths.GetParent(SpecialPaths.UserProfile) == SpecialPaths.ThisPc || !string.IsNullOrEmpty(SpecialPaths.GetParent(SpecialPaths.UserProfile)), "GetParent: Benutzerprofil liefert Pfad oder Dieser PC");
        Check(SpecialPaths.GetParent(SpecialPaths.ThisPc) == SpecialPaths.ThisPc, "GetParent: Dieser PC bleibt Dieser PC");
        CheckThrows<FileOperationException>(() => SpecialPaths.Resolve("   "), "Resolve: leerer Pfad wirft");
        Check(SpecialPaths.GetQuickAccess().Count == 6, "Schnellzugriff enthält 6 Ordner");
        Check(!SpecialPaths.IsPseudoPath(root) && SpecialPaths.IsPseudoPath(SpecialPaths.Network), "Pseudo-Pfaderkennung");
    }

    // ------------------------------------------------------------------
    private static void TestExplorerTakeover()
    {
        Section("ExplorerTakeover");
        Check(ExplorerTakeover.MapLocationToArgument("file:///C:/Users/finnw/Desktop/", "Desktop") == @"C:\Users\finnw\Desktop", "file-URL wird zu lokalem Ordnerpfad");
        Check(ExplorerTakeover.MapLocationToArgument("file:///C:/", "Lokaler Datenträger") == @"C:\", "file-URL Laufwerkswurzel bleibt Wurzel");
        Check(ExplorerTakeover.MapLocationToArgument("file://server/share/", "share") == @"\\server\share", "UNC-file-URL wird zu Netzlaufwerkspfad");
        Check(ExplorerTakeover.MapLocationToArgument("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "Dieser PC") == "Dieser PC", "Dieser-PC-CLSID wird zu Dieser PC");
        Check(ExplorerTakeover.MapLocationToArgument("shell:MyComputerFolder", "Dieser PC") == "Dieser PC", "shell:MyComputerFolder wird zu Dieser PC");
        Check(ExplorerTakeover.MapLocationToArgument("shell:Home", "Start") == "Dieser PC", "Windows-11-Start (Home) wird zu Dieser PC");
        Check(ExplorerTakeover.MapLocationToArgument("::{52205fd8-5dfb-447d-801a-d0b52f2e83e1}", "") == "Dieser PC", "Windows+E-CLSID wird zu Dieser PC");
        Check(ExplorerTakeover.MapLocationToArgument("", "Dieser PC") == "Dieser PC", "leere URL mit Name Dieser PC wird zu Dieser PC");
        Check(ExplorerTakeover.MapLocationToArgument("shell:RecycleBinFolder", "Papierkorb") is null, "Papierkorb bleibt beim Windows Explorer");
        Check(ExplorerTakeover.MapLocationToArgument("::{645FF040-5081-101B-9F08-00AA002F954E}", "Papierkorb") is null, "Papierkorb-CLSID wird nicht übernommen");
        Check(ExplorerTakeover.MapLocationToArgument("shell:ControlPanelFolder", "Systemsteuerung") is null, "Systemsteuerung bleibt beim Windows Explorer");
        Check(ExplorerTakeover.MapLocationToArgument("::{26EE0668-A00A-44D7-99A5-9E74C3F0D3A2}", "Systemsteuerung") is null, "Systemsteuerungs-CLSID wird nicht übernommen");
        Check(ExplorerTakeover.MapLocationToArgument("https://example.com/", "Beispiel") is null, "Web-Adressen werden nicht übernommen");
        Check(ExplorerTakeover.MapLocationToArgument(null, null) is null, "leere Angaben werden nicht übernommen");
    }

    // ------------------------------------------------------------------
    private static async Task TestFileSystemService(string root)
    {
        Section("FileSystemService");
        var fs = new FileSystemService();
        var ws = Path.Combine(root, "fs");
        Directory.CreateDirectory(ws);

        Check(FileSystemService.ValidateName("  gültiger Name.txt ") == "gültiger Name.txt", "ValidateName: trimmt gültigen Namen");
        CheckThrows<FileOperationException>(() => FileSystemService.ValidateName("bad<name"), "ValidateName: ungültige Zeichen");
        CheckThrows<FileOperationException>(() => FileSystemService.ValidateName("CON"), "ValidateName: reservierter Name");
        CheckThrows<FileOperationException>(() => FileSystemService.ValidateName("name."), "ValidateName: Punkt am Ende");
        CheckThrows<FileOperationException>(() => FileSystemService.ValidateName(""), "ValidateName: leer");

        var alphaDir = await fs.CreateDirectoryAsync(ws, "Alpha");
        var betaDir = await fs.CreateDirectoryAsync(ws, "Beta");
        await fs.CreateFileAsync(ws, "alpha.txt");
        await File.WriteAllTextAsync(Path.Combine(ws, "alpha.txt"), "Hallo");
        await File.WriteAllBytesAsync(Path.Combine(ws, "big.bin"), new byte[1500 * 1024]);
        await File.WriteAllBytesAsync(Path.Combine(ws, "image.png"), [0x89, 0x50, 0x4E, 0x47]);
        await File.WriteAllBytesAsync(Path.Combine(ws, "archiv.zip"), [0x50, 0x4B]);
        var hidden = Path.Combine(ws, "geheim.txt");
        await File.WriteAllTextAsync(hidden, "versteckt");
        SetHidden(hidden);
        var old = Path.Combine(ws, "old.txt");
        await File.WriteAllTextAsync(old, "alt");
        File.SetLastWriteTime(old, new DateTime(2020, 1, 1));

        var berichte = Path.Combine(ws, "Berichte");
        Directory.CreateDirectory(Path.Combine(berichte, "Archiv"));
        await File.WriteAllTextAsync(Path.Combine(berichte, "Q1 Bericht.txt"), "Q1");
        await File.WriteAllTextAsync(Path.Combine(berichte, "Q2 Bericht.md"), "Q2");
        await File.WriteAllTextAsync(Path.Combine(berichte, "Archiv", "alt Bericht.txt"), "alt");

        Check(alphaDir == Path.Combine(ws, "Alpha") && Directory.Exists(betaDir), "Ordner erstellen");
        await CheckThrowsAsync<FileOperationException>(() => fs.CreateDirectoryAsync(ws, "Alpha"), "Doppelter Ordner wirft");
        await CheckThrowsAsync<FileOperationException>(() => fs.CreateFileAsync(ws, "alpha.txt"), "Doppelte Datei wirft");

        var progressCount = 0;
        var reporter = new ImmediateProgress<IReadOnlyList<FileSystemItem>>(_ => progressCount++);
        var visible = await fs.LoadDirectoryAsync(ws, showHidden: false, showExtensions: true, reporter, CancellationToken.None);
        Check(progressCount > 0, "LoadDirectoryAsync meldet Batches");
        Check(visible.Any(i => i.Name == "Alpha" && i.IsFolder), "LoadDirectoryAsync liefert Ordner");
        Check(visible.Any(i => i.Name == "alpha.txt" && i.SizeBytes == 5), "LoadDirectoryAsync liefert Datei mit Größe");
        Check(!visible.Any(i => i.Name == "geheim.txt"), "Versteckte Datei wird ohne showHidden ausgeblendet");
        Check(visible.Count == 8, $"LoadDirectoryAsync erwartet 8 sichtbare Elemente, gefunden {visible.Count}");

        var all = await fs.LoadDirectoryAsync(ws, showHidden: true, showExtensions: false, null, CancellationToken.None);
        Check(all.Any(i => i.Name == "geheim.txt" && i.IsHidden), "Versteckte Datei wird mit showHidden geliefert");
        Check(all.Single(i => i.Name == "alpha.txt").DisplayName == "alpha", "Dateiendung wird bei showExtensions=false ausgeblendet");
        Check(visible.Single(i => i.Name == "alpha.txt").DisplayName == "alpha.txt", "Dateiendung bleibt bei showExtensions=true");

        progressCount = 0;
        var searchResults = new List<FileSystemItem>();
        var searchProgress = new ImmediateProgress<IReadOnlyList<FileSystemItem>>(batch => searchResults.AddRange(batch));
        var outcome = await fs.SearchAsync(ws, new SearchQuery { Text = "Bericht", IncludeSubfolders = true }, false, true, searchProgress, CancellationToken.None);
        Check(outcome.Count == 4 && searchResults.Count == 4, $"Suche 'Bericht' inkl. Unterordner erwartet 4, gefunden {outcome.Count}");
        Check(!outcome.LimitReached, "Suche ohne Limit");
        Check(searchResults.Any(i => i.FullPath.EndsWith("Archiv\\alt Bericht.txt")), "Suche findet Datei in Unterordner");

        var flat = await fs.SearchAsync(ws, new SearchQuery { Text = "Bericht", IncludeSubfolders = false }, false, true, null, CancellationToken.None);
        Check(flat.Count == 1, "Suche ohne Unterordner findet nur den Ordner Berichte");
        var folders = await fs.SearchAsync(ws, new SearchQuery { Text = "Bericht", Kind = SearchKindFilter.Folders, IncludeSubfolders = true }, false, true, null, CancellationToken.None);
        Check(folders.Count == 1, "Suche mit Filter Ordner");
        var docs = await fs.SearchAsync(ws, new SearchQuery { Text = "Bericht", Kind = SearchKindFilter.Documents, IncludeSubfolders = true }, false, true, null, CancellationToken.None);
        Check(docs.Count == 3, $"Suche mit Filter Dokumente erwartet 3, gefunden {docs.Count}");
        var ext = await fs.SearchAsync(ws, new SearchQuery { Text = "*.txt Bericht", IncludeSubfolders = true }, false, true, null, CancellationToken.None);
        Check(ext.Count == 2, $"Suche mit Endung *.txt und Bericht erwartet 2, gefunden {ext.Count}");
        var between = await fs.SearchAsync(ws, new SearchQuery { Text = "big", Size = SearchSizeFilter.Between1And100Mb }, false, true, null, CancellationToken.None);
        Check(between.Count == 1, "Suche mit Größenfilter 1–100 MB");
        var huge = await fs.SearchAsync(ws, new SearchQuery { Text = "big", Size = SearchSizeFilter.LargerThan100Mb }, false, true, null, CancellationToken.None);
        Check(huge.Count == 0, "Suche mit Größenfilter > 100 MB");
        var recent = await fs.SearchAsync(ws, new SearchQuery { Text = "Bericht", Date = SearchDateFilter.Today, IncludeSubfolders = true }, false, true, null, CancellationToken.None);
        Check(recent.Count == 4, "Suche mit Datumsfilter Heute");
        var oldSearch = await fs.SearchAsync(ws, new SearchQuery { Text = "old", Date = SearchDateFilter.Last7Days }, false, true, null, CancellationToken.None);
        Check(oldSearch.Count == 0, "Suche mit Datumsfilter Letzte 7 Tage schließt alte Datei aus");
        var limited = await fs.SearchAsync(ws, new SearchQuery { Text = "Bericht", MaxResults = 2, IncludeSubfolders = true }, false, true, null, CancellationToken.None);
        Check(limited.Count == 2 && limited.LimitReached, "Suche respektiert MaxResults");

        var renamed = await fs.RenameAsync(Path.Combine(ws, "alpha.txt"), "gamma.txt");
        Check(renamed == Path.Combine(ws, "gamma.txt") && File.Exists(renamed), "Datei umbenennen");
        await CheckThrowsAsync<FileOperationException>(() => fs.RenameAsync(renamed, "big.bin"), "Umbenennen auf vorhandenen Namen wirft");
        var winIniPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "win.ini");
        if (File.Exists(winIniPath))
        {
            await CheckThrowsAsync<FileOperationException>(() => fs.RenameAsync(winIniPath, "vexora-test.ini"), "Systemdatei kann nicht umbenannt werden");
            Check(File.Exists(winIniPath), "Systemdatei bleibt nach Umbenennungsversuch unverändert");
        }
        Check(FileSystemService.GetUniqueName(ws, "gamma", ".txt", isFolder: false) == "gamma (2).txt", "GetUniqueName findet freien Namen");
        Check(FileSystemService.GetDisplayName("Bericht.final.docx", false, false) == "Bericht.final", "GetDisplayName entfernt nur letzte Endung");
        Check(FileSystemService.GetDisplayName("Ordner.mit.Punkt", true, false) == "Ordner.mit.Punkt", "GetDisplayName lässt Ordnernamen unverändert");

        var stats = await fs.GetFolderStatsAsync(Path.Combine(ws, "Berichte"));
        Check(stats.Files == 3 && stats.Folders == 1 && stats.SizeBytes == 2 + 2 + 3, $"GetFolderStatsAsync erwartet 3 Dateien, 1 Ordner, 7 Bytes; erhalten {stats.Files}/{stats.Folders}/{stats.SizeBytes}");

        var created = await FileSystemServiceTestCreateFile(fs, ws, "neu.txt");
        Check(File.Exists(created), "CreateFileAsync erstellt leere Datei");

        var permTarget = Path.Combine(ws, "delete-me.txt");
        await File.WriteAllTextAsync(permTarget, "weg");
        var deleted = await fs.DeleteAsync([permTarget], permanent: true, null, CancellationToken.None);
        Check(deleted.Deleted == 1 && !File.Exists(permTarget), "Endgültiges Löschen");

        var trashTarget = Path.Combine(ws, "trash-me.txt");
        await File.WriteAllTextAsync(trashTarget, "in den Papierkorb");
        try
        {
            var recycled = await fs.DeleteAsync([trashTarget], permanent: false, null, CancellationToken.None);
            Check(recycled.Deleted == 1 && !File.Exists(trashTarget), "Löschen in den Papierkorb (SHFileOperation)");
        }
        catch (Exception ex) when (ex is FileOperationException or IOException or UnauthorizedAccessException)
        {
            Check(false, "Löschen in den Papierkorb warf: " + ex.Message);
        }

        var protectedWinIni = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "win.ini");
        if (File.Exists(protectedWinIni))
        {
            var protectedDelete = await fs.DeleteAsync([protectedWinIni], permanent: true, null, CancellationToken.None);
            Check(protectedDelete.Deleted == 0 && protectedDelete.Errors.Count == 1 && File.Exists(protectedWinIni), "Geschützter Systempfad wird nicht gelöscht");
        }
    }

    private static async Task<string> FileSystemServiceTestCreateFile(FileSystemService fs, string ws, string name)
    {
        var path = await fs.CreateFileAsync(ws, name);
        Check(new FileInfo(path).Length == 0, "Neue Datei ist leer");
        return path;
    }

    // ------------------------------------------------------------------
    private static async Task TestFileOperationService(string root)
    {
        Section("FileOperationService");
        var ops = new FileOperationService();
        var ws = Path.Combine(root, "ops");
        var src = Path.Combine(ws, "src");
        var dst = Path.Combine(ws, "dst");
        var dst2 = Path.Combine(ws, "dst2");
        Directory.CreateDirectory(src);
        Directory.CreateDirectory(dst);
        Directory.CreateDirectory(dst2);
        var sourceFile = Path.Combine(src, "datei.txt");
        await File.WriteAllTextAsync(sourceFile, "Inhalt 1");

        var reportCount = 0;
        var progress = new ImmediateProgress<OperationProgress>(_ => reportCount++);
        var copied = await ops.CopyOrMoveAsync([sourceFile], dst, move: false, (_, _) => ConflictAction.Replace, progress, CancellationToken.None);
        Check(copied.Copied == 1 && File.Exists(Path.Combine(dst, "datei.txt")), "Datei kopieren");
        Check(await File.ReadAllTextAsync(Path.Combine(dst, "datei.txt")) == "Inhalt 1", "Kopierte Datei hat gleichen Inhalt");
        Check(reportCount > 0, "Kopieren meldet Fortschritt");

        var skipped = await ops.CopyOrMoveAsync([sourceFile], dst, move: false, (_, _) => ConflictAction.Skip, null, CancellationToken.None);
        Check(skipped.Skipped == 1 && skipped.Copied == 0, "Konflikt: Überspringen");

        var both = await ops.CopyOrMoveAsync([sourceFile], dst, move: false, (_, _) => ConflictAction.KeepBoth, null, CancellationToken.None);
        Check(both.Copied == 1 && File.Exists(Path.Combine(dst, "datei (2).txt")), "Konflikt: Beide behalten");

        await File.WriteAllTextAsync(sourceFile, "Inhalt 2");
        var replaced = await ops.CopyOrMoveAsync([sourceFile], dst, move: false, (_, _) => ConflictAction.Replace, null, CancellationToken.None);
        Check(replaced.Copied == 1 && await File.ReadAllTextAsync(Path.Combine(dst, "datei.txt")) == "Inhalt 2", "Konflikt: Ersetzen");

        var movedFile = Path.Combine(dst, "datei (2).txt");
        var moved = await ops.CopyOrMoveAsync([movedFile], dst2, move: true, (_, _) => ConflictAction.Replace, null, CancellationToken.None);
        Check(moved.Moved == 1 && !File.Exists(movedFile) && File.Exists(Path.Combine(dst2, "datei (2).txt")), "Datei verschieben");

        var tree = Path.Combine(src, "baum");
        Directory.CreateDirectory(Path.Combine(tree, "unter"));
        await File.WriteAllTextAsync(Path.Combine(tree, "unter", "tief.txt"), "tief");
        await File.WriteAllTextAsync(Path.Combine(tree, "oben.txt"), "oben");
        var treeResult = await ops.CopyOrMoveAsync([tree], dst2, move: false, (_, _) => ConflictAction.Replace, null, CancellationToken.None);
        Check(treeResult.Copied >= 1 && File.Exists(Path.Combine(dst2, "baum", "unter", "tief.txt")), "Ordner rekursiv kopieren");
        Check(await File.ReadAllTextAsync(Path.Combine(dst2, "baum", "unter", "tief.txt")) == "tief", "Rekursiv kopierte Datei hat gleichen Inhalt");

        await CheckThrowsAsync<FileOperationException>(() => ops.CopyOrMoveAsync([Path.Combine(dst2, "baum")], Path.Combine(dst2, "baum", "unter"), move: false, (_, _) => ConflictAction.Replace, null, CancellationToken.None), "Ordner in sich selbst kopieren wirft");

        var missing = await ops.CopyOrMoveAsync([Path.Combine(ws, "gibt-es-nicht.txt")], dst2, move: false, (_, _) => ConflictAction.Replace, null, CancellationToken.None);
        Check(missing.Errors.Count == 1 && missing.Copied == 0, "Fehlende Quelle wird als Fehler gemeldet");

        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var winIni = Path.Combine(windows, "win.ini");
        if (File.Exists(winIni))
        {
            var protectedMove = await ops.CopyOrMoveAsync([winIni], dst2, move: true, (_, _) => ConflictAction.Replace, null, CancellationToken.None);
            Check(protectedMove.Errors.Count == 1 && File.Exists(winIni), "Geschützte Systemdatei wird nicht verschoben");
        }

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await CheckThrowsAsync<OperationCanceledException>(() => ops.CopyOrMoveAsync([sourceFile], dst2, move: false, (_, _) => ConflictAction.Replace, null, cts.Token), "Abbruch wirft OperationCanceledException");

        Check(FileOperationService.IsSameOrSubPath(Path.Combine(ws, "a", "b"), Path.Combine(ws, "a")), "IsSameOrSubPath: Unterordner");
        Check(FileOperationService.IsSameOrSubPath(Path.Combine(ws, "a"), Path.Combine(ws, "a")), "IsSameOrSubPath: gleicher Pfad");
        Check(!FileOperationService.IsSameOrSubPath(Path.Combine(ws, "ab"), Path.Combine(ws, "a")), "IsSameOrSubPath: ähnlicher Name ist kein Unterordner");
    }

    // ------------------------------------------------------------------
    private static void TestSorter()
    {
        Section("FileSystemSorter");
        FileSystemItem Item(string name, bool folder, long size, string type) => new()
        {
            Name = name,
            DisplayName = name,
            FullPath = @"C:\tmp\" + name,
            IsFolder = folder,
            SizeBytes = size,
            TypeName = type
        };

        var items = new List<FileSystemItem>
        {
            Item("Zeta", true, 0, "Ordner"),
            Item("b.txt", false, 2, "Textdokument"),
            Item("Alpha", true, 0, "Ordner"),
            Item("a.txt", false, 5, "Textdokument")
        };
        var byName = FileSystemSorter.Sort(items, SortField.Name, descending: false);
        Check(byName[0].Name == "Alpha" && byName[1].Name == "Zeta" && byName[2].Name == "a.txt" && byName[3].Name == "b.txt", "Sortierung: Ordner zuerst, dann Name aufsteigend");

        var byNameDesc = FileSystemSorter.Sort(items, SortField.Name, descending: true);
        Check(byNameDesc[0].Name == "Zeta" && byNameDesc[1].Name == "Alpha" && byNameDesc[2].Name == "b.txt" && byNameDesc[3].Name == "a.txt", "Sortierung: Name absteigend");
        Check(byNameDesc.Take(2).All(i => i.IsFolder), "Sortierung: Ordner bleiben bei absteigend zuerst");

        var bySize = FileSystemSorter.Sort(items, SortField.Size, descending: true);
        Check(bySize.Where(i => !i.IsFolder).Select(i => i.SizeBytes).SequenceEqual(new long[] { 5, 2 }), "Sortierung: Größe absteigend");

        var byType = FileSystemSorter.Sort(items, SortField.Type, descending: false);
        Check(byType.Take(2).All(i => i.IsFolder), "Sortierung: Typ mit Ordnern zuerst");
        var drives = FileSystemSorter.SortDrives([Item("D:\\", true, 0, ""), Item("C:\\", true, 0, "")]);
        Check(drives[0].Name == "C:\\" && drives[1].Name == "D:\\", "SortDrives sortiert Laufwerke");
    }

    // ------------------------------------------------------------------
    private static void TestSettingsService(string root)
    {
        Section("SettingsService");
        var dir = Path.Combine(root, "settings");
        var service = new SettingsService(dir);
        var defaults = service.Load();
        Check(defaults.Theme == ThemeMode.Dark && defaults.Accent == "Blau" && defaults.ConfirmDelete && defaults.ShowExtensions, "Standardwerte ohne Datei");

        defaults.Theme = ThemeMode.Light;
        defaults.Accent = "Cyan";
        defaults.ShowHidden = true;
        defaults.ShowPreviewPane = false;
        defaults.DefaultViewMode = ViewMode.Details;
        defaults.Favorites.Add(@"C:\Test");
        defaults.FolderColors[@"C:\Test"] = "#22C55E";
        defaults.WindowLeft = double.NaN;
        defaults.WindowTop = 120;
        Check(service.Save(defaults), "Save meldet Erfolg");
        var loaded = service.Load();
        Check(loaded.Theme == ThemeMode.Light && loaded.Accent == "Cyan" && loaded.ShowHidden && !loaded.ShowPreviewPane, "Einstellungen werden korrekt geladen");
        Check(loaded.DefaultViewMode == ViewMode.Details && loaded.Favorites.Contains(@"C:\Test"), "Ansicht und Favoriten werden geladen");
        Check(loaded.FolderColors[@"C:\Test"] == "#22C55E", "Ordnerfarbe wird geladen");
        Check(double.IsNaN(loaded.WindowLeft) && loaded.WindowTop == 120, "NaN und Fensterposition werden korrekt serialisiert");

        var invalidEnum = new AppSettings { Theme = (ThemeMode)99, DefaultViewMode = (ViewMode)99, WindowWidth = double.PositiveInfinity };
        Check(service.Save(invalidEnum), "Save mit ungültigen Werten wird bereinigt");
        var sanitized = service.Load();
        Check(sanitized.Theme == ThemeMode.Dark && sanitized.DefaultViewMode == ViewMode.LargeIcons && sanitized.WindowWidth == 1360, "Ungültige Enum- und Zahlenwerte werden bereinigt");

        File.WriteAllText(service.SettingsPath, "{ kaputt");
        var recovered = service.Load();
        Check(recovered.Theme == ThemeMode.Dark && service.LastError is not null, "Defekte Einstellungsdatei fällt auf Standardwerte zurück");
        Check(File.Exists(service.SettingsPath + ".corrupt"), "Defekte Einstellungsdatei wird gesichert");
        Check(service.Save(new AppSettings()), "Save nach Wiederherstellung funktioniert");
    }

    // ------------------------------------------------------------------
    private static async Task TestUpdateService(string root)
    {
        Section("UpdateService");
        var staging = Path.Combine(root, "update-staging");
        var payloadDir = Path.Combine(root, "payload");
        Directory.CreateDirectory(payloadDir);
        var payloadZip = Path.Combine(root, "update.zip");
        await File.WriteAllTextAsync(Path.Combine(payloadDir, "VexoraExplorer.exe"), "fake exe");
        await File.WriteAllTextAsync(Path.Combine(payloadDir, "apply-update.ps1"), "fake updater");
        ZipFile.CreateFromDirectory(payloadDir, payloadZip);
        var zipBytes = await File.ReadAllBytesAsync(payloadZip);
        var goodHash = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
        var badBytes = Encoding.UTF8.GetBytes("kein zip");
        var badZip = Path.Combine(root, "noexe.zip");
        var noExeDir = Path.Combine(root, "noexe");
        Directory.CreateDirectory(noExeDir);
        await File.WriteAllTextAsync(Path.Combine(noExeDir, "liesmich.txt"), "ohne exe");
        ZipFile.CreateFromDirectory(noExeDir, badZip);
        var noExeBytes = await File.ReadAllBytesAsync(badZip);
        var noExeHash = Convert.ToHexString(SHA256.HashData(noExeBytes)).ToLowerInvariant();

        await using var server = new TinyHttpServer();
        server.Start();
        server.AddJson("/latest-404", 404, "{\"message\":\"Not Found\"}");
        server.AddJson("/latest-same", 200, BuildReleaseJson("v1.0.0", server.BaseUrl));
        server.AddJson("/latest-new", 200, BuildReleaseJson("v2.0.0", server.BaseUrl));
        server.AddJson("/latest-noasset", 200, "{\"tag_name\":\"v2.0.0\",\"name\":\"Ohne Paket\",\"assets\":[]}");
        server.AddJson("/latest-badver", 200, BuildReleaseJson("nightly", server.BaseUrl));
        server.AddJson("/latest-badhost", 200, BuildReleaseJson("v2.0.0", server.BaseUrl, "https://evil.example.com/VexoraExplorer-win-x64.zip"));
        server.AddBytes("/zip/VexoraExplorer-win-x64.zip", "application/zip", zipBytes);
        server.AddBytes("/zip-noexe/VexoraExplorer-win-x64.zip", "application/zip", noExeBytes);
        server.AddBytes("/zip-bad/VexoraExplorer-win-x64.zip", "application/zip", badBytes);
        server.AddText("/sum", $"{goodHash}  VexoraExplorer-win-x64.zip\n");
        server.AddText("/sum-bad", $"{new string('0', 64)}  VexoraExplorer-win-x64.zip\n");
        server.AddText("/sum-missing", $"{new string('a', 64)}  anderes.zip\n");
        server.AddText("/sum-noexe", $"{noExeHash}  VexoraExplorer-win-x64.zip\n");
        server.Start();

        var service404 = new UpdateService(new HttpClient(), server.Url("/latest-404"), staging);
        var r404 = await service404.CheckForUpdatesAsync("1.0.0");
        Check(!r404.IsUpdateAvailable && r404.Latest is null && r404.Message.Contains("Release"), "Update: 404 bedeutet kein Release");

        var service = new UpdateService(new HttpClient(), server.Url("/latest-new"), staging);
        var check = await service.CheckForUpdatesAsync("1.0.0");
        Check(check.IsUpdateAvailable && check.Latest is not null && check.Latest.Version == "2.0.0", "Update: neuere Version wird erkannt");
        Check(check.Latest!.Title == "Vexora Explorer 2.0.0" && check.Latest.Notes.Contains("Neuerungen") && check.Latest.IsPrerelease == false, "Update: Release-Metadaten werden gelesen");
        Check(check.Latest.DownloadUrl == server.Url("/zip/VexoraExplorer-win-x64.zip") && check.Latest.ChecksumUrl == server.Url("/sum"), "Update: Download- und Prüfsummen-URL");
        Check(check.Message.Contains("Neue Version 2.0.0"), "Update: Meldung bei neuer Version");

        var same = await new UpdateService(new HttpClient(), server.Url("/latest-same"), staging).CheckForUpdatesAsync("1.0.0");
        Check(!same.IsUpdateAvailable && same.Latest is not null && same.Message.Contains("neueste Version"), "Update: gleiche Version ist aktuell");
        var newerCurrent = await new UpdateService(new HttpClient(), server.Url("/latest-same"), staging).CheckForUpdatesAsync("1.5.0");
        Check(!newerCurrent.IsUpdateAvailable, "Update: installierte neuere Version meldet kein Update");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), server.Url("/latest-noasset"), staging).CheckForUpdatesAsync("1.0.0"), "Update: Release ohne Paket wirft");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), server.Url("/latest-badver"), staging).CheckForUpdatesAsync("1.0.0"), "Update: ungültige Version wirft");

        var info = check.Latest!;
        var downloadProgress = 0;
        var download = await service.DownloadUpdateAsync(info, new ImmediateProgress<UpdateDownloadProgress>(_ => downloadProgress++));
        Check(download.Version == "2.0.0" && download.Sha256 == goodHash && File.Exists(download.ZipPath), "Update: Download mit gültiger Prüfsumme");
        Check(downloadProgress > 0, "Update: Download meldet Fortschritt");

        var staging2 = Path.Combine(root, "update-staging2");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), null, staging2).DownloadUpdateAsync(WithUrls(info, server.Url("/zip/VexoraExplorer-win-x64.zip"), null), null), "Update: fehlende Prüfsummendatei wirft");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), null, staging2).DownloadUpdateAsync(WithUrls(info, server.Url("/zip/VexoraExplorer-win-x64.zip"), server.Url("/sum-missing")), null), "Update: Prüfsumme ohne Paket-Eintrag wirft");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), null, staging2).DownloadUpdateAsync(WithUrls(info, server.Url("/zip/VexoraExplorer-win-x64.zip"), server.Url("/sum-bad")), null), "Update: falsche Prüfsumme wirft");
        Check(!Directory.Exists(staging2) || !Directory.GetFiles(staging2, "*.zip", SearchOption.AllDirectories).Any(), "Update: Download mit falscher Prüfsumme wird gelöscht");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), null, staging2).DownloadUpdateAsync(WithUrls(info, "https://evil.example.com/VexoraExplorer-win-x64.zip", server.Url("/sum")), null), "Update: fremder Download-Host wird abgelehnt");
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), null, staging2).DownloadUpdateAsync(WithUrls(info, server.Url("/zip-bad/VexoraExplorer-win-x64.zip"), server.Url("/sum-bad")), null), "Update: ungültiges Paket mit falscher Prüfsumme wirft");
        var noExeDownload = await new UpdateService(new HttpClient(), null, staging2).DownloadUpdateAsync(WithUrls(info, server.Url("/zip-noexe/VexoraExplorer-win-x64.zip"), server.Url("/sum-noexe")), null);
        await CheckThrowsAsync<InvalidOperationException>(() => new UpdateService(new HttpClient(), null, staging2).ExtractUpdateAsync(noExeDownload, null), "Update: Paket ohne VexoraExplorer.exe wirft beim Entpacken");

        var appDir = await service.ExtractUpdateAsync(download, null);
        Check(File.Exists(Path.Combine(appDir, "VexoraExplorer.exe")) && File.Exists(Path.Combine(appDir, "apply-update.ps1")), "Update: Paket wird entpackt");

        Check(UpdateService.IsNewerVersion("v1.2.0", "1.1.9"), "Update: IsNewerVersion erkennt neuere Version");
        Check(!UpdateService.IsNewerVersion("1.0.0", "1.0.0"), "Update: IsNewerVersion bei gleicher Version falsch");
        Check(UpdateService.TryParseVersion("v2.3.4-beta.1", out var parsed) && parsed == new Version(2, 3, 4, 0), "Update: Version mit Präfix und Suffix parsen");
        Check(!UpdateService.TryParseVersion("abc", out _), "Update: ungültige Version wird abgelehnt");
        Check(UpdateService.FormatVersion(new Version(1, 2, 3)) == "1.2.3" && UpdateService.FormatVersion(new Version(1, 2, 3, 4)) == "1.2.3.4", "Update: Version formatieren");
    }

    // ------------------------------------------------------------------
    private static void TestReleaseNotes()
    {
        Section("ReleaseNotes");
        var markdown = "## Was ist neu\r\n\r\n- **Autoupdater** mit Windows-Benachrichtigung\r\n- [Doku](https://example.com) und `Code`\r\n";
        var summary = ReleaseNotes.Summarize(markdown);
        Check(summary.Contains("Was ist neu") && summary.Contains("Autoupdater") && summary.Contains("Windows-Benachrichtigung"), "ReleaseNotes: Markdown wird in Text umgewandelt");
        Check(!summary.Contains("##") && !summary.Contains("**") && !summary.Contains("https://") && !summary.Contains("-" + " "), "ReleaseNotes: Markdown-Zeichen werden entfernt");
        Check(summary.Contains("Doku") && summary.Contains("Code"), "ReleaseNotes: Links und Code bleiben als Text");
        Check(ReleaseNotes.Summarize("   ") == string.Empty && ReleaseNotes.Summarize(null) == string.Empty, "ReleaseNotes: leere Hinweise liefern leeren Text");
        var longSummary = ReleaseNotes.Summarize("sehr langer Text " + new string('x', 500), 60);
        Check(longSummary.Length <= 60 && longSummary.EndsWith("…"), "ReleaseNotes: lange Hinweise werden gekürzt");

        var info = new UpdateInfo { Version = "2.0.0", Notes = markdown };
        var (title, body) = ReleaseNotes.BuildNotification(info);
        Check(title == "Update 2.0.0 verfügbar", "ReleaseNotes: Benachrichtigungstitel nennt die Version");
        Check(body.Contains("Öffnen Sie Vexora Explorer") && body.Contains("Was ist neu") && body.Contains("Autoupdater") && body.Length <= 250, "ReleaseNotes: Benachrichtigung fordert zum Öffnen auf und nennt Neuerungen");
        var (_, emptyBody) = ReleaseNotes.BuildNotification(new UpdateInfo { Version = "2.0.0", Notes = string.Empty });
        Check(emptyBody == "Öffnen Sie Vexora Explorer, um das Update zu installieren.", "ReleaseNotes: Benachrichtigung ohne Hinweise");
        var plain = ReleaseNotes.ToPlainText(markdown + "\r\n```bat\r\ninstall.bat\r\n```\r\n");
        Check(plain.Contains("Was ist neu\n") && plain.Contains("• Autoupdater mit Windows-Benachrichtigung"), "ReleaseNotes: Klartext behält Zeilen und Aufzählungspunkte");
        Check(!plain.Contains("##") && !plain.Contains("**") && !plain.Contains("```") && !plain.Contains("install.bat"), "ReleaseNotes: Klartext entfernt Markdown und Codeblöcke");
        Check(ReleaseNotes.ToPlainText(null) == string.Empty && ReleaseNotes.ToPlainText("  ") == string.Empty, "ReleaseNotes: Klartext bei leeren Hinweisen");
    }

    // ------------------------------------------------------------------
    private static async Task TestUpdateWatcher(string root)
    {
        Section("UpdateWatcher");
        var notified = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var info = new UpdateInfo { Version = "3.0.0" };
        Check(UpdateWatcher.ShouldNotify(info, notified), "UpdateWatcher: neue Version wird gemeldet");
        notified.Add("3.0.0");
        Check(!UpdateWatcher.ShouldNotify(info, notified), "UpdateWatcher: gleiche Version wird nur einmal gemeldet");

        await using var server = new TinyHttpServer();
        server.Start();
        server.AddJson("/latest", 200, BuildReleaseJson("v2.0.0", server.BaseUrl));
        var service = new UpdateService(new HttpClient(), server.Url("/latest"), Path.Combine(root, "watcher-staging"));
        using var watcher = new UpdateWatcher(service, "1.0.0");
        var count = 0;
        var first = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.UpdateAvailable += update =>
        {
            Interlocked.Increment(ref count);
            first.TrySetResult(update.Version);
        };
        watcher.Start(TimeSpan.Zero, TimeSpan.FromMilliseconds(150));
        var completed = await Task.WhenAny(first.Task, Task.Delay(5000));
        Check(completed == first.Task && first.Task.Result == "2.0.0", "UpdateWatcher: findet neuere Version im Hintergrund");
        await Task.Delay(700);
        Check(Volatile.Read(ref count) == 1, "UpdateWatcher: meldet dieselbe Version nicht mehrfach");
    }

    private static UpdateInfo WithUrls(UpdateInfo source, string downloadUrl, string? checksumUrl) => new()
    {
        Version = source.Version,
        TagName = source.TagName,
        Title = source.Title,
        Notes = source.Notes,
        PublishedAt = source.PublishedAt,
        ReleasePageUrl = source.ReleasePageUrl,
        DownloadUrl = downloadUrl,
        ChecksumUrl = checksumUrl,
        AssetSize = source.AssetSize,
        IsPrerelease = source.IsPrerelease
    };

    private static string BuildReleaseJson(string tag, string baseUrl, string? downloadUrl = null)
    {
        downloadUrl ??= baseUrl + "/zip/VexoraExplorer-win-x64.zip";
        return JsonSerializer.Serialize(new
        {
            tag_name = tag,
            name = tag == "v2.0.0" ? "Vexora Explorer 2.0.0" : "Vexora Explorer " + tag.TrimStart('v'),
            body = "Neuerungen in dieser Version.",
            published_at = "2026-12-20T12:00:00Z",
            html_url = "https://github.com/Max11954/Vexora-Explorer/releases/tag/" + tag,
            prerelease = false,
            assets = new object[]
            {
                new { name = AppInfo.ReleaseAssetName, browser_download_url = downloadUrl, size = 12345 },
                new { name = AppInfo.ChecksumAssetName, browser_download_url = baseUrl + "/sum", size = 100 }
            }
        });
    }
}

internal sealed class ImmediateProgress<T> : IProgress<T>
{
    private readonly Action<T> _handler;
    public ImmediateProgress(Action<T> handler) => _handler = handler;
    public void Report(T value) => _handler(value);
}

/// <summary>Minimaler HTTP-Server auf 127.0.0.1 für Update-Tests (ohne Adminrechte, ohne externe Abhängigkeiten).</summary>
internal sealed class TinyHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Dictionary<string, (int Status, string ContentType, byte[] Body)> _routes = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public string BaseUrl { get; private set; } = string.Empty;
    public string Url(string path) => BaseUrl + path;

    public void AddJson(string path, int status, string json) => AddBytes(path, status, "application/json", Encoding.UTF8.GetBytes(json));
    public void AddText(string path, string text) => AddBytes(path, 200, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(text));
    public void AddBytes(string path, string contentType, byte[] bytes) => AddBytes(path, 200, contentType, bytes);

    private void AddBytes(string path, int status, string contentType, byte[] body)
        => _routes["/" + path.Trim('/')] = (status, contentType, body);

    public void Start()
    {
        _listener.Start();
        var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        BaseUrl = $"http://127.0.0.1:{port}";
        _loop = Task.Run(AcceptLoopAsync);
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_cts.Token); }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException) { break; }
            _ = Task.Run(() => HandleAsync(client));
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, false, 4096, leaveOpen: true);
                var requestLine = await reader.ReadLineAsync();
                if (string.IsNullOrEmpty(requestLine)) return;
                string? header;
                do { header = await reader.ReadLineAsync(); } while (!string.IsNullOrEmpty(header));

                var parts = requestLine.Split(' ');
                var path = parts.Length > 1 ? parts[1] : "/";
                if (path.Length == 0) path = "/";
                if (!_routes.TryGetValue(path, out var route)) route = (404, "application/json", Encoding.UTF8.GetBytes("{\"message\":\"Not Found\"}"));
                var statusText = route.Status switch { 200 => "OK", 404 => "Not Found", _ => "Error" };
                var headerBytes = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {route.Status} {statusText}\r\nContent-Type: {route.ContentType}\r\nContent-Length: {route.Body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(headerBytes);
                await stream.WriteAsync(route.Body);
                await stream.FlushAsync();
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        if (_loop is not null)
        {
            try { await _loop; } catch (Exception) { }
        }
        _cts.Dispose();
    }
}
