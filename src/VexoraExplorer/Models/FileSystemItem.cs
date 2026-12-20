using System.Windows.Media;

namespace VexoraExplorer.Models;

/// <summary>Ein Eintrag in der Dateiliste, ein Laufwerk oder ein Suchergebnis.</summary>
public sealed class FileSystemItem : ObservableObject
{
    private static readonly Brush DefaultFolderBrush = CreateFrozenBrush(0xF5, 0xB9, 0x42);
    private static readonly Brush DefaultDriveBrush = CreateFrozenBrush(0x60, 0xA5, 0xFA);

    private string _displayName = string.Empty;
    private ImageSource? _icon;
    private Brush _glyphBrush = DefaultFolderBrush;

    public string FullPath { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsFolder { get; init; }
    public bool IsDrive { get; init; }
    public bool IsNetworkDrive { get; init; }
    public bool IsHidden { get; init; }
    public bool IsProtected { get; init; }
    public long SizeBytes { get; init; }
    public DateTime Modified { get; init; }
    public DateTime Created { get; init; }
    public DateTime Accessed { get; init; }
    public FileAttributes Attributes { get; init; }
    public string Extension { get; init; } = string.Empty;
    public string TypeName { get; init; } = string.Empty;
    public string? DriveLabel { get; init; }
    public string? DriveFormat { get; init; }
    public long TotalSize { get; init; }
    public long FreeSpace { get; init; }
    public string Glyph { get; init; } = "\uE8B7";
    public string ParentPath { get; init; } = string.Empty;

    public string DisplayName
    {
        get => _displayName;
        set => SetProperty(ref _displayName, value);
    }

    public ImageSource? Icon
    {
        get => _icon;
        set => SetProperty(ref _icon, value);
    }

    public Brush GlyphBrush
    {
        get => _glyphBrush;
        set => SetProperty(ref _glyphBrush, value);
    }

    public bool HasCustomColor { get; private set; }

    public string SizeText => IsDrive
        ? (TotalSize > 0 ? $"{FileFormatting.FormatSize(TotalSize - FreeSpace)} frei von {FileFormatting.FormatSize(TotalSize)}" : "Nicht bereit")
        : IsFolder ? string.Empty : FileFormatting.FormatSize(SizeBytes);

    public string CompactSizeText => IsDrive ? SizeText : IsFolder ? string.Empty : FileFormatting.FormatSize(SizeBytes);

    public string TileSubtitle => IsFolder ? (IsDrive ? SizeText : "Ordner") : SizeText;

    public string ModifiedText => Modified == DateTime.MinValue ? string.Empty : Modified.ToString("dd.MM.yyyy HH:mm");

    public string CreatedText => Created == DateTime.MinValue ? string.Empty : Created.ToString("dd.MM.yyyy HH:mm:ss");

    public string AccessedText => Accessed == DateTime.MinValue ? string.Empty : Accessed.ToString("dd.MM.yyyy HH:mm:ss");

    public double UsagePercent => IsDrive && TotalSize > 0
        ? Math.Clamp((TotalSize - FreeSpace) * 100d / TotalSize, 0, 100)
        : IsFolder ? 0 : 0;

    public string UsageText => IsDrive && TotalSize > 0
        ? $"{UsagePercent:0} % belegt"
        : IsFolder ? "Ordner" : TypeName;

    public string SearchSubtitle => IsFolder ? (ParentPath.Length > 0 ? ParentPath : FullPath) : $"{TypeName} · {SizeText}";

    public void ApplyFolderColor(string? hex)
    {
        if (!IsFolder || string.IsNullOrWhiteSpace(hex) || !TryParseColor(hex, out var color))
        {
            HasCustomColor = false;
            GlyphBrush = IsDrive ? DefaultDriveBrush : DefaultFolderBrush;
            return;
        }

        HasCustomColor = true;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        GlyphBrush = brush;
    }

    public static bool TryParseColor(string hex, out Color color)
    {
        color = Colors.Transparent;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        try
        {
            var obj = ColorConverter.ConvertFromString(hex.Trim());
            if (obj is Color c)
            {
                color = c;
                return true;
            }
        }
        catch (FormatException)
        {
        }
        return false;
    }

    public static Brush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
