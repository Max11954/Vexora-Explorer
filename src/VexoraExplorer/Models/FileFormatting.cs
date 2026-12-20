using System.Globalization;

namespace VexoraExplorer.Models;

/// <summary>Formatierung und Typzuordnung für Dateien.</summary>
public static class FileFormatting
{
    private static readonly Dictionary<string, string> TypeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        [".txt"] = "Textdokument",
        [".md"] = "Markdown-Dokument",
        [".rtf"] = "RTF-Dokument",
        [".doc"] = "Word-Dokument",
        [".docx"] = "Word-Dokument",
        [".xls"] = "Excel-Arbeitsmappe",
        [".xlsx"] = "Excel-Arbeitsmappe",
        [".ppt"] = "PowerPoint-Präsentation",
        [".pptx"] = "PowerPoint-Präsentation",
        [".pdf"] = "PDF-Dokument",
        [".png"] = "PNG-Bild",
        [".jpg"] = "JPEG-Bild",
        [".jpeg"] = "JPEG-Bild",
        [".gif"] = "GIF-Bild",
        [".bmp"] = "Bitmap-Bild",
        [".webp"] = "WebP-Bild",
        [".svg"] = "SVG-Grafik",
        [".ico"] = "Icon",
        [".tif"] = "TIFF-Bild",
        [".tiff"] = "TIFF-Bild",
        [".mp3"] = "MP3-Audiodatei",
        [".wav"] = "WAV-Audiodatei",
        [".flac"] = "FLAC-Audiodatei",
        [".aac"] = "AAC-Audiodatei",
        [".ogg"] = "OGG-Audiodatei",
        [".m4a"] = "M4A-Audiodatei",
        [".mp4"] = "MP4-Video",
        [".mkv"] = "MKV-Video",
        [".avi"] = "AVI-Video",
        [".mov"] = "MOV-Video",
        [".wmv"] = "WMV-Video",
        [".webm"] = "WebM-Video",
        [".zip"] = "ZIP-Archiv",
        [".7z"] = "7-Zip-Archiv",
        [".rar"] = "RAR-Archiv",
        [".tar"] = "TAR-Archiv",
        [".gz"] = "GZip-Archiv",
        [".exe"] = "Anwendung",
        [".msi"] = "Windows Installer-Paket",
        [".bat"] = "Stapeldatei",
        [".cmd"] = "Stapeldatei",
        [".ps1"] = "PowerShell-Skript",
        [".lnk"] = "Verknüpfung",
        [".dll"] = "Anwendungserweiterung",
        [".json"] = "JSON-Datei",
        [".xml"] = "XML-Dokument",
        [".csv"] = "CSV-Datei",
        [".html"] = "HTML-Dokument",
        [".htm"] = "HTML-Dokument",
        [".css"] = "CSS-Stylesheet",
        [".js"] = "JavaScript-Datei",
        [".ts"] = "TypeScript-Datei",
        [".cs"] = "C#-Quellcode",
        [".py"] = "Python-Quellcode",
        [".log"] = "Protokolldatei",
        [".ini"] = "Konfigurationsdatei",
        [".cfg"] = "Konfigurationsdatei",
        [".yaml"] = "YAML-Datei",
        [".yml"] = "YAML-Datei",
        [".iso"] = "Datenträgerabbild",
        [".ttf"] = "TrueType-Schriftart",
        [".otf"] = "OpenType-Schriftart"
    };

    public static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico" };

    public static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".markdown", ".json", ".xml", ".csv", ".tsv", ".log", ".ini", ".cfg", ".conf",
        ".yaml", ".yml", ".toml", ".html", ".htm", ".css", ".scss", ".js", ".mjs", ".cjs", ".ts", ".tsx",
        ".jsx", ".cs", ".xaml", ".csproj", ".sln", ".props", ".targets", ".py", ".java", ".c", ".h", ".cpp",
        ".hpp", ".go", ".rs", ".php", ".rb", ".sh", ".bash", ".bat", ".cmd", ".ps1", ".psm1", ".sql",
        ".gitignore", ".gitattributes", ".editorconfig", ".env", ".config", ".manifest", ".diff", ".patch"
    };

    public static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".docx", ".rtf", ".pdf", ".xps", ".oxps", ".odt" };

    public static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".7z", ".rar", ".tar", ".gz", ".bz2", ".xz", ".iso" };

    public static string GetTypeName(string extension, bool isFolder)
    {
        if (isFolder) return "Ordner";
        if (string.IsNullOrWhiteSpace(extension)) return "Datei";
        return TypeNames.TryGetValue(extension, out var name) ? name : extension.TrimStart('.').ToUpperInvariant() + "-Datei";
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 0) return "–";
        if (bytes < 1024) return string.Create(CultureInfo.CurrentCulture, $"{bytes} Bytes");
        double value = bytes;
        string[] units = ["KB", "MB", "GB", "TB", "PB"];
        int unit = -1;
        do
        {
            value /= 1024d;
            unit++;
        } while (value >= 1024d && unit < units.Length - 1);

        string format = value >= 100 ? "0" : value >= 10 ? "0.0" : "0.00";
        return string.Create(CultureInfo.CurrentCulture, $"{value.ToString(format, CultureInfo.CurrentCulture)} {units[unit]}");
    }

    public static string FormatCount(int count) => count == 1 ? "1 Element" : $"{count:N0} Elemente";
}
