using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VexoraExplorer.Models;

namespace VexoraExplorer.Views;

public partial class ColorWindow : Window
{
    /// <summary>Hex-Farbe, leer für Standardfarbe, null für Abbruch.</summary>
    public string? Result { get; private set; }

    public ColorWindow(string? currentHex, IReadOnlyList<FolderColorOption> colors, int folderCount)
    {
        InitializeComponent();
        SubtitleText.Text = folderCount == 1
            ? "Wählen Sie eine Farbe für das Ordnersymbol. Die Farbe wird lokal in Ihren Einstellungen gespeichert."
            : $"Wählen Sie eine Farbe für {folderCount} ausgewählte Ordner.";
        ColorsList.ItemsSource = colors;
        Loaded += (_, _) => Focus();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void Color_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FolderColorOption option })
        {
            Result = option.Hex;
            Close();
        }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        Result = string.Empty;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Result = null;
        Close();
    }
}
