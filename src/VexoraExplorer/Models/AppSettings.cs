namespace VexoraExplorer.Models;

/// <summary>Persistente Benutzereinstellungen. Es werden keine Zugangsdaten gespeichert.</summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;
    public string Accent { get; set; } = "Blau";
    public bool ShowHidden { get; set; }
    public bool ShowExtensions { get; set; } = true;
    public bool ShowPreviewPane { get; set; } = true;
    public ViewMode DefaultViewMode { get; set; } = ViewMode.LargeIcons;
    public SortField DefaultSortField { get; set; } = SortField.Name;
    public bool DefaultSortDescending { get; set; }
    public bool ConfirmDelete { get; set; } = true;
    public bool SearchSubfolders { get; set; } = true;
    public string StartupMode { get; set; } = "Last";
    public string LastFolder { get; set; } = string.Empty;
    public double WindowWidth { get; set; } = 1360;
    public double WindowHeight { get; set; } = 860;
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public bool WindowMaximized { get; set; }
    public List<string> Favorites { get; set; } = [];
    public Dictionary<string, string> FolderColors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> FolderUsage { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
