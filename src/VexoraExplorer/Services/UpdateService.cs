using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Prüft GitHub-Releases, lädt das Updatepaket, verifiziert die SHA-256-Prüfsumme und startet den Updater.</summary>
public sealed class UpdateService
{
    private readonly HttpClient _httpClient;
    private readonly string _releasesApiUrl;
    private readonly string _stagingRoot;

    public UpdateService(HttpClient? httpClient = null, string? releasesApiUrl = null, string? stagingRoot = null)
    {
        _httpClient = httpClient ?? new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = true, AutomaticDecompression = System.Net.DecompressionMethods.All });
        _releasesApiUrl = releasesApiUrl ?? AppInfo.ReleasesApiUrl;
        _stagingRoot = stagingRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexora", "Explorer", "Updates");
        _httpClient.Timeout = TimeSpan.FromMinutes(10);
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
        {
            _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(AppInfo.UserAgent, AppInfo.Version));
        }
        if (!_httpClient.DefaultRequestHeaders.Accept.Any())
        {
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(_releasesApiUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return new UpdateCheckResult(false, null, "Es wurde noch kein Release veröffentlicht.");
        }
        if (!response.IsSuccessStatusCode)
        {
            var hint = (int)response.StatusCode == 403 ? " Das GitHub-Abfragelimit ist möglicherweise erreicht. Versuchen Sie es später erneut." : string.Empty;
            throw new InvalidOperationException($"GitHub antwortet mit Status {(int)response.StatusCode}.{hint}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() ?? string.Empty : string.Empty;
        if (!TryParseVersion(tag, out var latestVersion))
        {
            throw new InvalidOperationException("Das Release enthält keine gültige Versionsnummer.");
        }

        var asset = FindAsset(root, AppInfo.ReleaseAssetName);
        if (asset is null)
        {
            throw new InvalidOperationException($"Das Release {tag} enthält kein Updatepaket ({AppInfo.ReleaseAssetName}).");
        }
        var checksumAsset = FindAsset(root, AppInfo.ChecksumAssetName);

        var info = new UpdateInfo
        {
            Version = FormatVersion(latestVersion),
            TagName = tag,
            Title = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? tag : tag,
            Notes = root.TryGetProperty("body", out var bodyElement) ? bodyElement.GetString() ?? string.Empty : string.Empty,
            PublishedAt = root.TryGetProperty("published_at", out var publishedElement) && publishedElement.TryGetDateTimeOffset(out var published) ? published : DateTimeOffset.MinValue,
            ReleasePageUrl = root.TryGetProperty("html_url", out var htmlElement) ? htmlElement.GetString() ?? AppInfo.RepositoryUrl : AppInfo.RepositoryUrl,
            DownloadUrl = asset.Value.Url,
            AssetSize = asset.Value.Size,
            ChecksumUrl = checksumAsset?.Url,
            IsPrerelease = root.TryGetProperty("prerelease", out var preElement) && preElement.GetBoolean()
        };

        if (!TryParseVersion(currentVersion, out var current))
        {
            current = new Version(0, 0, 0);
        }

        if (latestVersion > current)
        {
            return new UpdateCheckResult(true, info, $"Neue Version {info.Version} verfügbar (installiert: {FormatVersion(current)}).");
        }

        return new UpdateCheckResult(false, info, $"Sie verwenden die neueste Version ({FormatVersion(current)}).");
    }

    private static (string Url, long Size)? FindAsset(JsonElement root, string assetName)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
            if (!string.Equals(name, assetName, StringComparison.OrdinalIgnoreCase)) continue;
            var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
            if (string.IsNullOrWhiteSpace(url)) continue;
            var size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var value) ? value : 0;
            return (url, size);
        }
        return null;
    }

    public async Task<UpdateDownloadResult> DownloadUpdateAsync(UpdateInfo info, IProgress<UpdateDownloadProgress>? progress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(info.DownloadUrl) || !IsAllowedDownloadUri(info.DownloadUrl, out var uri))
        {
            throw new InvalidOperationException("Die Download-Adresse des Releases ist ungültig oder nicht erlaubt.");
        }

        if (string.IsNullOrWhiteSpace(info.ChecksumUrl) || !IsAllowedDownloadUri(info.ChecksumUrl, out _))
        {
            throw new InvalidOperationException("Für dieses Release fehlt die Prüfsummendatei (SHA256SUMS.txt). Aus Sicherheitsgründen wird das Update nicht installiert.");
        }

        var expectedHash = await FetchExpectedHashAsync(info.ChecksumUrl, Path.GetFileName(uri.LocalPath), cancellationToken).ConfigureAwait(false);
        var versionDir = Path.Combine(_stagingRoot, SanitizeVersionForPath(info.Version));
        Directory.CreateDirectory(versionDir);
        var zipPath = Path.Combine(versionDir, AppInfo.ReleaseAssetName);

        progress?.Report(new UpdateDownloadProgress(0, info.AssetSize, 0, "Update wird heruntergeladen…"));
        using var response = await _httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? info.AssetSize;
        var buffer = new byte[128 * 1024];
        long received = 0;
        var stopwatch = Stopwatch.StartNew();
        var lastReport = -1000L;

        await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
        await using (var output = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                received += read;
                if (stopwatch.ElapsedMilliseconds - lastReport > 90 || (total > 0 && received >= total))
                {
                    lastReport = stopwatch.ElapsedMilliseconds;
                    var percent = total > 0 ? Math.Min(100, received * 100d / total) : 0;
                    progress?.Report(new UpdateDownloadProgress(received, total, percent, "Update wird heruntergeladen…"));
                }
            }
            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        var actualHash = await ComputeSha256Async(zipPath, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(zipPath);
            throw new InvalidOperationException("Die Prüfsumme des Updatepakets stimmt nicht überein. Der Download wurde verworfen.");
        }

        progress?.Report(new UpdateDownloadProgress(received, Math.Max(total, received), 100, "Download und Prüfsumme in Ordnung."));
        return new UpdateDownloadResult(zipPath, actualHash, info.Version);
    }

    private async Task<string> FetchExpectedHashAsync(string checksumUrl, string assetFileName, CancellationToken cancellationToken)
    {
        var text = await _httpClient.GetStringAsync(checksumUrl, cancellationToken).ConfigureAwait(false);
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;
            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) continue;
            var hash = parts[0].Trim();
            var file = parts[1].Trim().TrimStart('*');
            if (file.StartsWith("./", StringComparison.Ordinal)) file = file[2..];
            if (string.Equals(Path.GetFileName(file), assetFileName, StringComparison.OrdinalIgnoreCase) && hash.Length == 64)
            {
                return hash;
            }
        }
        throw new InvalidOperationException($"In {AppInfo.ChecksumAssetName} wurde keine Prüfsumme für {assetFileName} gefunden.");
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 128, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public Task<string> ExtractUpdateAsync(UpdateDownloadResult download, IProgress<UpdateDownloadProgress>? progress, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            progress?.Report(new UpdateDownloadProgress(0, 0, 0, "Update wird entpackt…"));
            var versionDir = Path.GetDirectoryName(download.ZipPath) ?? throw new InvalidOperationException("Ungültiger Updatepfad.");
            var appDir = Path.Combine(versionDir, "app");
            try
            {
                if (Directory.Exists(appDir)) Directory.Delete(appDir, true);
                Directory.CreateDirectory(appDir);
                ZipFile.ExtractToDirectory(download.ZipPath, appDir, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                throw new InvalidOperationException("Das Updatepaket konnte nicht entpackt werden: " + ex.Message, ex);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(Path.Combine(appDir, "VexoraExplorer.exe")))
            {
                throw new InvalidOperationException("Das Updatepaket ist unvollständig (VexoraExplorer.exe fehlt).");
            }
            progress?.Report(new UpdateDownloadProgress(0, 0, 100, "Update ist bereit."));
            return appDir;
        }, cancellationToken);
    }

    /// <summary>Startet einen PowerShell-Helfer, der nach dem Beenden der App die Dateien austauscht und Vexora Explorer neu startet.</summary>
    public void LaunchUpdater(string stagedAppDirectory)
    {
        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var updater = Path.Combine(installDir, "apply-update.ps1");
        if (!File.Exists(updater))
        {
            throw new FileOperationException("Der Update-Helfer (apply-update.ps1) fehlt im Installationsordner. Bitte installieren Sie Vexora Explorer neu.");
        }
        if (!File.Exists(Path.Combine(stagedAppDirectory, "VexoraExplorer.exe")))
        {
            throw new FileOperationException("Das vorbereitete Update ist unvollständig.");
        }

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = installDir
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(updater);
        startInfo.ArgumentList.Add("-InstallDir");
        startInfo.ArgumentList.Add(installDir);
        startInfo.ArgumentList.Add("-SourceDir");
        startInfo.ArgumentList.Add(stagedAppDirectory);
        startInfo.ArgumentList.Add("-ExeName");
        startInfo.ArgumentList.Add("VexoraExplorer.exe");
        startInfo.ArgumentList.Add("-WaitPid");
        startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
        try
        {
            Process.Start(startInfo)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new FileOperationException("Der Update-Helfer konnte nicht gestartet werden: " + ex.Message, ex);
        }
    }

    public static bool IsNewerVersion(string candidate, string current)
    {
        return TryParseVersion(candidate, out var c) && TryParseVersion(current, out var cur) && c > cur;
    }

    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim().TrimStart('v', 'V');
        var cut = value.IndexOfAny(['-', '+']);
        if (cut >= 0) value = value[..cut];
        if (!Version.TryParse(value, out var parsed)) return false;
        version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision));
        return parsed.Major >= 0;
    }

    public static string FormatVersion(Version version)
        => version.Revision > 0 ? $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}" : $"{version.Major}.{version.Minor}.{version.Build}";

    private static bool IsAllowedDownloadUri(string url, out Uri uri)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri!)) return false;
        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                   || uri.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase)
                   || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }
        return uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase));
    }

    private static string SanitizeVersionForPath(string version)
    {
        var chars = version.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray();
        return new string(chars);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
