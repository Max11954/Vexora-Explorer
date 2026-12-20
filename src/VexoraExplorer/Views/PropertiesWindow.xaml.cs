using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.Views;

public partial class PropertiesWindow : Window
{
    private readonly FileSystemItem _item;
    private readonly ShellService _shell;
    private readonly CancellationTokenSource _cts = new();

    public PropertiesWindow(FileSystemItem item, Func<CancellationToken, Task<FolderStats>> statsProvider, ShellService shell)
    {
        InitializeComponent();
        _item = item;
        _shell = shell;
        Title = $"Eigenschaften – {item.DisplayName}";
        ItemIcon.Item = item;
        NameText.Text = item.DisplayName;
        TypeText.Text = item.TypeName;
        NameValue.Text = item.Name;
        TypeValue.Text = item.TypeName + (item.IsHidden ? " · versteckt" : string.Empty);
        LocationValue.Text = item.IsDrive ? "Dieser PC" : (Path.GetDirectoryName(item.FullPath.TrimEnd(Path.DirectorySeparatorChar)) ?? item.FullPath);
        ModifiedValue.Text = item.ModifiedText.Length > 0 ? item.ModifiedText : "–";
        CreatedValue.Text = item.CreatedText.Length > 0 ? item.CreatedText : "–";
        AccessedValue.Text = item.AccessedText.Length > 0 ? item.AccessedText : "–";
        AttributesValue.Text = DescribeAttributes(item.Attributes);
        PathValue.Text = item.FullPath;

        if (item.IsDrive)
        {
            SizeValue.Text = item.SizeText;
            DriveRow.Visibility = Visibility.Visible;
            DriveValue.Text = $"{(string.IsNullOrWhiteSpace(item.DriveFormat) ? "Unbekanntes Dateisystem" : item.DriveFormat)} · {item.UsageText}";
        }
        else if (item.IsFolder)
        {
            SizeValue.Text = "Wird berechnet…";
        }
        else
        {
            SizeValue.Text = item.SizeText;
        }

        Loaded += async (_, _) =>
        {
            if (!item.IsFolder || item.IsDrive) return;
            try
            {
                var stats = await statsProvider(_cts.Token);
                if (_cts.IsCancellationRequested) return;
                SizeValue.Text = $"{FileFormatting.FormatSize(stats.SizeBytes)} · {stats.Files:N0} Dateien · {stats.Folders:N0} Ordner";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                if (!_cts.IsCancellationRequested) SizeValue.Text = "Größe konnte nicht berechnet werden: " + ex.Message;
            }
        };
        Closed += (_, _) => _cts.Cancel();
    }

    private static string DescribeAttributes(FileAttributes attributes)
    {
        var parts = new List<string>();
        if ((attributes & FileAttributes.ReadOnly) != 0) parts.Add("Schreibgeschützt");
        if ((attributes & FileAttributes.Hidden) != 0) parts.Add("Versteckt");
        if ((attributes & FileAttributes.System) != 0) parts.Add("Systemdatei");
        if ((attributes & FileAttributes.Archive) != 0) parts.Add("Archiv");
        if ((attributes & FileAttributes.ReparsePoint) != 0) parts.Add("Verknüpfung / Reparse-Punkt");
        if ((attributes & FileAttributes.Directory) != 0) parts.Add("Ordner");
        return parts.Count == 0 ? "Normal" : string.Join(", ", parts);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void WindowsProperties_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ErrorText.Visibility = Visibility.Collapsed;
            _shell.ShowWindowsProperties(new WindowInteropHelper(this).Handle, _item.FullPath);
        }
        catch (FileOperationException ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
