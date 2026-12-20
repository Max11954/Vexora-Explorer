using System.Windows.Media;

namespace VexoraExplorer.Models;

public sealed record AccentOption(string Key, string Label, string Primary, string Hover, string Pressed, string Light)
{
    public override string ToString() => Label;
}

public sealed record FolderColorOption(string Name, string Hex, Brush Brush);

/// <summary>Akzentfarben und Ordnerfarben der Vexora-Oberfläche.</summary>
public static class ThemePalette
{
    public static readonly IReadOnlyList<AccentOption> Accents =
    [
        new("Blau", "Vexora Blau", "#3B82F6", "#2563EB", "#1D4ED8", "#60A5FA"),
        new("Azur", "Azur", "#0EA5E9", "#0284C7", "#0369A1", "#38BDF8"),
        new("Indigo", "Indigo", "#6366F1", "#4F46E5", "#4338CA", "#818CF8"),
        new("Cyan", "Cyan", "#06B6D4", "#0891B2", "#0E7490", "#22D3EE")
    ];

    public static readonly IReadOnlyList<FolderColorOption> FolderColors = BuildFolderColors();

    public static AccentOption GetAccent(string? key)
        => Accents.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Accents[0];

    private static IReadOnlyList<FolderColorOption> BuildFolderColors()
    {
        (string Name, string Hex)[] items =
        [
            ("Blau", "#3B82F6"),
            ("Himmelblau", "#38BDF8"),
            ("Türkis", "#14B8A6"),
            ("Grün", "#22C55E"),
            ("Gelb", "#F5B942"),
            ("Orange", "#F97316"),
            ("Rot", "#EF4444"),
            ("Rosé", "#EC4899"),
            ("Violett", "#8B5CF6"),
            ("Grau", "#94A3B8")
        ];
        return items.Select(i =>
        {
            var color = (Color)ColorConverter.ConvertFromString(i.Hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return new FolderColorOption(i.Name, i.Hex, brush);
        }).ToList();
    }
}
