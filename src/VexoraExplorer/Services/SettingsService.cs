using System.Text.Json;
using System.Text.Json.Serialization;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Lädt und speichert Einstellungen als JSON unter %APPDATA%\Vexora\Explorer.</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();

    public string SettingsDirectory { get; }
    public string SettingsPath { get; }
    public string? LastError { get; private set; }

    public SettingsService(string? settingsDirectory = null)
    {
        SettingsDirectory = settingsDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vexora", "Explorer");
        SettingsPath = Path.Combine(SettingsDirectory, "settings.json");
    }

    public AppSettings Load()
    {
        lock (_gate)
        {
            LastError = null;
            if (!File.Exists(SettingsPath)) return new AppSettings();

            try
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
                return Sanitize(settings);
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                LastError = "Die Einstellungen konnten nicht gelesen werden. Es werden Standardwerte verwendet.";
                TryBackupCorruptFile();
                return new AppSettings();
            }
        }
    }

    public bool Save(AppSettings settings)
    {
        lock (_gate)
        {
            LastError = null;
            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                var json = JsonSerializer.Serialize(Sanitize(settings), JsonOptions);
                var temp = SettingsPath + ".tmp";
                File.WriteAllText(temp, json);
                File.Move(temp, SettingsPath, true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                LastError = "Die Einstellungen konnten nicht gespeichert werden: " + ex.Message;
                return false;
            }
        }
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            var backup = SettingsPath + ".corrupt";
            File.Copy(SettingsPath, backup, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    private static AppSettings Sanitize(AppSettings settings)
    {
        if (!Enum.IsDefined(settings.Theme)) settings.Theme = ThemeMode.Dark;
        if (!Enum.IsDefined(settings.DefaultViewMode)) settings.DefaultViewMode = ViewMode.LargeIcons;
        if (!Enum.IsDefined(settings.DefaultSortField)) settings.DefaultSortField = SortField.Name;
        if (string.IsNullOrWhiteSpace(settings.Accent)) settings.Accent = "Blau";
        if (string.IsNullOrWhiteSpace(settings.StartupMode)) settings.StartupMode = "Last";

        settings.Favorites ??= [];
        settings.FolderUsage ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        settings.FolderColors ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        settings.Favorites = settings.Favorites.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        settings.FolderColors = new Dictionary<string, string>(settings.FolderColors, StringComparer.OrdinalIgnoreCase);
        settings.FolderUsage = new Dictionary<string, int>(settings.FolderUsage, StringComparer.OrdinalIgnoreCase);

        if (!double.IsFinite(settings.WindowWidth) || settings.WindowWidth < 900) settings.WindowWidth = 1360;
        if (!double.IsFinite(settings.WindowHeight) || settings.WindowHeight < 600) settings.WindowHeight = 860;
        if (settings.WindowWidth > 10000) settings.WindowWidth = 1360;
        if (settings.WindowHeight > 10000) settings.WindowHeight = 860;
        if (!double.IsFinite(settings.WindowLeft)) settings.WindowLeft = double.NaN;
        if (!double.IsFinite(settings.WindowTop)) settings.WindowTop = double.NaN;
        return settings;
    }
}
