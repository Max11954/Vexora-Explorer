namespace VexoraExplorer.Models;

public sealed record OperationProgress(
    string CurrentItem,
    long BytesDone,
    long BytesTotal,
    int ItemsDone,
    int ItemsTotal,
    double Percent,
    string Status);

public sealed class OperationResult
{
    public int Copied { get; set; }
    public int Moved { get; set; }
    public int Deleted { get; set; }
    public int Skipped { get; set; }
    public bool Cancelled { get; set; }
    public List<string> Errors { get; } = [];

    public bool HasErrors => Errors.Count > 0;
}

public sealed class FileOperationException : Exception
{
    public FileOperationException(string message) : base(message) { }
    public FileOperationException(string message, Exception inner) : base(message, inner) { }
}

public sealed class PreviewResult
{
    public PreviewKind Kind { get; init; }
    public string Text { get; init; } = string.Empty;
    public System.Windows.Media.ImageSource? Image { get; init; }
    public bool IsTruncated { get; init; }
    public string? Hint { get; init; }
}

public sealed class SearchQuery
{
    public string Text { get; init; } = string.Empty;
    public SearchKindFilter Kind { get; init; } = SearchKindFilter.All;
    public SearchDateFilter Date { get; init; } = SearchDateFilter.Any;
    public SearchSizeFilter Size { get; init; } = SearchSizeFilter.Any;
    public bool IncludeSubfolders { get; init; } = true;
    public int MaxResults { get; init; } = 5000;
}
