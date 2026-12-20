namespace VexoraExplorer.Services;

/// <summary>Schreibt lokale Diagnosemeldungen (nur auf diesem PC, keine Übertragung).</summary>
public static class AppLog
{
    private static readonly object Gate = new();

    public static string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexora", "Explorer", "logs");

    public static string LogPath => Path.Combine(LogDirectory, "app.log");

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(LogDirectory);
                var info = new FileInfo(LogPath);
                if (info.Exists && info.Length > 1024 * 512)
                {
                    try { File.Move(LogPath, LogPath + ".old", true); } catch (Exception) { }
                }
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
        }
        catch (Exception)
        {
            // Diagnose darf die Anwendung niemals beeinflussen.
        }
    }
}
