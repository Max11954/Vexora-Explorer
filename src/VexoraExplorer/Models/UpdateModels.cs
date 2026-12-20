namespace VexoraExplorer.Models;

public sealed class UpdateInfo
{
    public string Version { get; init; } = string.Empty;
    public string TagName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public DateTimeOffset PublishedAt { get; init; }
    public string ReleasePageUrl { get; init; } = string.Empty;
    public string DownloadUrl { get; init; } = string.Empty;
    public string? ChecksumUrl { get; init; }
    public long AssetSize { get; init; }
    public bool IsPrerelease { get; init; }
}

public sealed record UpdateCheckResult(bool IsUpdateAvailable, UpdateInfo? Latest, string Message);

public sealed record UpdateDownloadProgress(long BytesReceived, long TotalBytes, double Percent, string Status);

public sealed record UpdateDownloadResult(string ZipPath, string Sha256, string Version);
