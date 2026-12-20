using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VexoraExplorer.Models;

namespace VexoraExplorer.Views;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _onChanged;
    private bool _loading = true;

    public SettingsWindow(AppSettings settings, Action onChanged)
    {
        InitializeComponent();
        _settings = settings;
        _onChanged = onChanged;

        ThemeCombo.ItemsSource = new[]
        {
            new OptionItem<ThemeMode>(ThemeMode.Dark, "Dunkel"),
            new OptionItem<ThemeMode>(ThemeMode.Light, "Hell"),
            new OptionItem<ThemeMode>(ThemeMode.System, "System")
        };
        AccentCombo.ItemsSource = ThemePalette.Accents;
        StartupCombo.ItemsSource = new[]
        {
            new OptionItem<string>("Last", "Zuletzt geöffneten Ordner"),
            new OptionItem<string>("Home", "Benutzerprofil")
        };
        ViewCombo.ItemsSource = new[]
        {
            new OptionItem<ViewMode>(ViewMode.LargeIcons, "Große Symbole"),
            new OptionItem<ViewMode>(ViewMode.SmallIcons, "Kleine Symbole"),
            new OptionItem<ViewMode>(ViewMode.Tiles, "Kacheln"),
            new OptionItem<ViewMode>(ViewMode.List, "Liste"),
            new OptionItem<ViewMode>(ViewMode.Details, "Details")
        };

        ThemeCombo.SelectedValue = settings.Theme;
        AccentCombo.SelectedValue = settings.Accent;
        StartupCombo.SelectedValue = settings.StartupMode;
        ViewCombo.SelectedValue = settings.DefaultViewMode;
        ShowHiddenCheck.IsChecked = settings.ShowHidden;
        ShowExtensionsCheck.IsChecked = settings.ShowExtensions;
        ShowPreviewCheck.IsChecked = settings.ShowPreviewPane;
        ConfirmDeleteCheck.IsChecked = settings.ConfirmDelete;
        SearchSubfoldersCheck.IsChecked = settings.SearchSubfolders;
        UpdateAccentPreview(settings.Accent);
        _loading = false;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeCombo.SelectedValue is not ThemeMode theme) return;
        _settings.Theme = theme;
        _onChanged();
    }

    private void Accent_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || AccentCombo.SelectedValue is not string key) return;
        _settings.Accent = key;
        UpdateAccentPreview(key);
        _onChanged();
    }

    private void Startup_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || StartupCombo.SelectedValue is not string mode) return;
        _settings.StartupMode = mode;
        _onChanged();
    }

    private void View_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ViewCombo.SelectedValue is not ViewMode mode) return;
        _settings.DefaultViewMode = mode;
        _onChanged();
    }

    private void Option_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.ShowHidden = ShowHiddenCheck.IsChecked == true;
        _settings.ShowExtensions = ShowExtensionsCheck.IsChecked == true;
        _settings.ShowPreviewPane = ShowPreviewCheck.IsChecked == true;
        _settings.ConfirmDelete = ConfirmDeleteCheck.IsChecked == true;
        _settings.SearchSubfolders = SearchSubfoldersCheck.IsChecked == true;
        _onChanged();
    }

    private void UpdateAccentPreview(string? key)
    {
        var accent = ThemePalette.GetAccent(key);
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(accent.Primary);
            AccentPreview.Background = new SolidColorBrush(color);
        }
        catch (FormatException)
        {
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
