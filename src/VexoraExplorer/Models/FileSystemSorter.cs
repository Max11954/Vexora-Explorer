namespace VexoraExplorer.Models;

/// <summary>Sortierung mit Ordnern zuerst, danach nach dem gewählten Feld.</summary>
public static class FileSystemSorter
{
    public static List<FileSystemItem> Sort(IEnumerable<FileSystemItem> items, SortField field, bool descending)
    {
        var culture = StringComparer.CurrentCultureIgnoreCase;
        IOrderedEnumerable<FileSystemItem> ordered = items
            .OrderByDescending(i => i.IsFolder)
            .ThenBy(i => i, Comparer<FileSystemItem>.Create((a, b) =>
            {
                int result = field switch
                {
                    SortField.Size => a.SizeBytes.CompareTo(b.SizeBytes),
                    SortField.Type => culture.Compare(a.TypeName, b.TypeName),
                    SortField.DateModified => a.Modified.CompareTo(b.Modified),
                    _ => 0
                };
                if (result == 0) result = culture.Compare(a.Name, b.Name);
                return descending ? -result : result;
            }));
        return ordered.ToList();
    }

    public static List<FileSystemItem> SortDrives(IEnumerable<FileSystemItem> drives)
        => drives.OrderBy(d => d.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
}
