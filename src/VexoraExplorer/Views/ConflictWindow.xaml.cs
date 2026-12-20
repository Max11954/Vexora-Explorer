using System.Windows;
using System.Windows.Input;
using VexoraExplorer.Models;

namespace VexoraExplorer.Views;

public partial class ConflictWindow : Window
{
    public ConflictAction Result { get; private set; } = ConflictAction.Skip;
    public bool ApplyToAll => ApplyAllCheckBox.IsChecked == true;

    public ConflictWindow(string sourcePath, string targetPath)
    {
        InitializeComponent();

        var sourceIsDir = Directory.Exists(sourcePath);
        var targetIsDir = Directory.Exists(targetPath);
        var bothDirectories = sourceIsDir && targetIsDir;
        var name = Path.GetFileName(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var targetName = Path.GetFileName(targetPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        Title = "Namenskonflikt";
        MessageText.Text = bothDirectories
            ? $"Der Ordner „{targetName}“ existiert bereits im Ziel. Sie können die Inhalte zusammenführen, den neuen Ordner zusätzlich behalten oder ihn überspringen."
            : $"„{name}“ existiert bereits im Zielordner. Die vorhandene Datei bzw. der vorhandene Ordner „{targetName}“ kann ersetzt, übersprungen oder unter einem neuen Namen zusätzlich behalten werden.";
        SourceNameText.Text = name;
        TargetNameText.Text = targetName;
        SourceDetailsText.Text = Describe(sourcePath, sourceIsDir);
        TargetDetailsText.Text = Describe(targetPath, targetIsDir);
        ReplaceButton.Content = bothDirectories ? "Zusammenführen" : "Ersetzen";
        ApplyAllCheckBox.Visibility = bothDirectories ? Visibility.Visible : Visibility.Visible;
        HintText.Text = bothDirectories
            ? "„Zusammenführen“ fügt die Inhalte beider Ordner zusammen. Vorhandene Dateien mit gleichem Namen fragen erneut nach."
            : "„Ersetzen“ löscht das vorhandene Element dauerhaft. „Beide behalten“ kopiert das neue Element mit einem Zusatz wie „(2)“.";
        Loaded += (_, _) => KeepBothButton.Focus();
    }

    private static string Describe(string path, bool isDirectory)
    {
        try
        {
            if (isDirectory)
            {
                var info = new DirectoryInfo(path);
                return $"Ordner · geändert {info.LastWriteTime:dd.MM.yyyy HH:mm}";
            }
            var file = new FileInfo(path);
            return $"{FileFormatting.FormatSize(file.Length)} · geändert {file.LastWriteTime:dd.MM.yyyy HH:mm}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return isDirectory ? "Ordner" : "Datei";
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void KeepBoth_Click(object sender, RoutedEventArgs e) => Finish(ConflictAction.KeepBoth);
    private void Replace_Click(object sender, RoutedEventArgs e) => Finish(ConflictAction.Replace);
    private void Skip_Click(object sender, RoutedEventArgs e) => Finish(ConflictAction.Skip);

    private void Finish(ConflictAction action)
    {
        Result = action;
        Close();
    }
}
