using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Wechselt zwischen dunklem und hellem Design und setzt die Akzentfarbe zur Laufzeit.</summary>
public static class ThemeManager
{
    public static bool IsDarkActive { get; private set; } = true;

    public static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return true;
        }
    }

    public static void Apply(ThemeMode mode, string? accentKey)
    {
        var app = Application.Current;
        if (app is null) return;

        var dark = mode switch
        {
            ThemeMode.Dark => true,
            ThemeMode.Light => false,
            _ => IsSystemDark()
        };
        IsDarkActive = dark;

        var uri = new Uri(dark ? "Themes/Dark.xaml" : "Themes/Light.xaml", UriKind.Relative);
        var dictionary = new ResourceDictionary { Source = uri };
        var merged = app.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d => d.Contains("ThemeMarker"));
        if (existing is not null)
        {
            var index = merged.IndexOf(existing);
            merged[index] = dictionary;
        }
        else
        {
            merged.Insert(0, dictionary);
        }

        ApplyAccent(dictionary, ThemePalette.GetAccent(accentKey), dark);
    }

    private static void ApplyAccent(ResourceDictionary dictionary, AccentOption accent, bool dark)
    {
        var primary = Parse(accent.Primary);
        var hover = Parse(accent.Hover);
        var pressed = Parse(accent.Pressed);
        var light = Parse(accent.Light);
        var softAlpha = dark ? (byte)0x30 : (byte)0x22;
        var borderAlpha = dark ? (byte)0x90 : (byte)0x80;

        dictionary["AccentBrush"] = Frozen(primary);
        dictionary["AccentHoverBrush"] = Frozen(hover);
        dictionary["AccentPressedBrush"] = Frozen(pressed);
        dictionary["AccentLightBrush"] = Frozen(light);
        dictionary["AccentSoftBrush"] = Frozen(Color.FromArgb(softAlpha, primary.R, primary.G, primary.B));
        dictionary["AccentBorderBrush"] = Frozen(Color.FromArgb(borderAlpha, primary.R, primary.G, primary.B));
        dictionary["AccentForegroundBrush"] = Frozen(Colors.White);

        var gradient = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        gradient.GradientStops.Add(new GradientStop(light, 0));
        gradient.GradientStops.Add(new GradientStop(primary, 0.5));
        gradient.GradientStops.Add(new GradientStop(hover, 1));
        gradient.Freeze();
        dictionary["AccentGradientBrush"] = gradient;

        var logo = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        logo.GradientStops.Add(new GradientStop(light, 0));
        logo.GradientStops.Add(new GradientStop(primary, 0.55));
        logo.GradientStops.Add(new GradientStop(pressed, 1));
        logo.Freeze();
        dictionary["LogoGradientBrush"] = logo;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
