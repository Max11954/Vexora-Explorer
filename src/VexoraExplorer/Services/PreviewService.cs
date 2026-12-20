using System.IO.Compression;
using System.Text;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Erzeugt Vorschauen für Bilder, Textdateien und DOCX-Dokumente, ohne Dateien zu sperren.</summary>
public sealed class PreviewService
{
    private const int MaxTextChars = 24_000;
    private const int MaxTextBytes = 256 * 1024;
    private const long MaxImageBytes = 96L * 1024 * 1024;

    public async Task<PreviewResult> LoadAsync(FileSystemItem item, CancellationToken cancellationToken)
    {
        if (item.IsFolder || item.IsDrive)
        {
            return new PreviewResult { Kind = PreviewKind.Info, Hint = "Wählen Sie eine Datei aus, um eine Vorschau zu sehen." };
        }

        var extension = item.Extension.ToLowerInvariant();
        if (FileFormatting.ImageExtensions.Contains(extension))
        {
            return await Task.Run(() => LoadImage(item, cancellationToken), cancellationToken);
        }

        if (extension == ".docx")
        {
            return await Task.Run(() => LoadDocx(item, cancellationToken), cancellationToken);
        }

        if (FileFormatting.TextExtensions.Contains(extension))
        {
            return await Task.Run(() => LoadText(item, cancellationToken), cancellationToken);
        }

        if (extension == ".pdf")
        {
            return new PreviewResult
            {
                Kind = PreviewKind.Info,
                Hint = "Für PDF-Dateien ist keine interne Vorschau integriert. Öffnen Sie die Datei mit dem Standardprogramm."
            };
        }

        if (extension == ".xps" || extension == ".oxps")
        {
            return new PreviewResult
            {
                Kind = PreviewKind.Info,
                Hint = "XPS-Dokumente werden mit dem Standardprogramm geöffnet. Eine interne Vorschau ist nicht integriert."
            };
        }

        if (extension is ".exe" or ".dll" or ".msi" or ".zip" or ".7z" or ".rar")
        {
            return new PreviewResult { Kind = PreviewKind.Info, Hint = "Für diesen Dateityp steht keine interne Vorschau zur Verfügung." };
        }

        return new PreviewResult
        {
            Kind = PreviewKind.Info,
            Hint = "Für diesen Dateityp steht keine interne Vorschau zur Verfügung. Öffnen Sie die Datei mit dem Standardprogramm."
        };
    }

    private static PreviewResult LoadText(FileSystemItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(item.FullPath))
        {
            return new PreviewResult { Kind = PreviewKind.Info, Hint = "Die Datei wurde nicht gefunden." };
        }

        try
        {
            byte[] buffer;
            bool truncatedBySize;
            using (var stream = new FileStream(item.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var length = (int)Math.Min(stream.Length, MaxTextBytes);
                buffer = new byte[length];
                var offset = 0;
                while (offset < length)
                {
                    var read = stream.Read(buffer, offset, length - offset);
                    if (read <= 0) break;
                    offset += read;
                }
                truncatedBySize = stream.Length > MaxTextBytes;
                if (offset != buffer.Length) Array.Resize(ref buffer, offset);
            }
            cancellationToken.ThrowIfCancellationRequested();

            if (buffer.Length == 0)
            {
                return new PreviewResult { Kind = PreviewKind.Text, Text = string.Empty, Hint = "Die Datei ist leer." };
            }

            var sample = Math.Min(buffer.Length, 8192);
            for (var i = 0; i < sample; i++)
            {
                if (buffer[i] == 0)
                {
                    // UTF-16-Dateien enthalten Nullbytes; alles andere mit Nullbytes gilt als binär.
                    var isUtf16 = buffer.Length >= 2 && ((buffer[0] == 0xFF && buffer[1] == 0xFE) || (buffer[0] == 0xFE && buffer[1] == 0xFF));
                    if (!isUtf16)
                    {
                        return new PreviewResult { Kind = PreviewKind.Info, Hint = "Die Datei enthält binäre Daten und kann nicht als Text angezeigt werden." };
                    }
                    break;
                }
            }

            string text;
            var preamble = Encoding.UTF8.GetString(buffer, 0, Math.Min(buffer.Length, 4));
            if (buffer.Length >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
                text = Encoding.UTF8.GetString(buffer, 3, buffer.Length - 3);
            else if (buffer.Length >= 2 && buffer[0] == 0xFF && buffer[1] == 0xFE)
                text = Encoding.Unicode.GetString(buffer, 2, buffer.Length - 2);
            else if (buffer.Length >= 2 && buffer[0] == 0xFE && buffer[1] == 0xFF)
                text = Encoding.BigEndianUnicode.GetString(buffer, 2, buffer.Length - 2);
            else
                text = Encoding.UTF8.GetString(buffer);

            var truncated = truncatedBySize;
            if (text.Length > MaxTextChars)
            {
                text = text[..MaxTextChars];
                truncated = true;
            }

            // Abgeschnittene UTF-8-Sequenzen am Ende entfernen.
            if (truncatedBySize) text = text.TrimEnd('\uFFFD');
            return new PreviewResult
            {
                Kind = PreviewKind.Text,
                Text = text,
                IsTruncated = truncated,
                Hint = truncated ? "Vorschau gekürzt – die Datei ist größer als 256 KB." : null
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new PreviewResult { Kind = PreviewKind.Info, Hint = "Die Datei kann nicht gelesen werden: " + ex.Message };
        }
    }

    private static PreviewResult LoadDocx(FileSystemItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var archive = ZipFile.OpenRead(item.FullPath);
            var entry = archive.GetEntry("word/document.xml");
            if (entry is null)
            {
                return new PreviewResult { Kind = PreviewKind.Info, Hint = "Das Dokument enthält keinen lesbaren Textinhalt." };
            }
            using var stream = entry.Open();
            var document = XDocument.Load(stream);
            cancellationToken.ThrowIfCancellationRequested();
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var builder = new StringBuilder();
            foreach (var paragraph in document.Descendants(w + "p"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var line = string.Concat(paragraph.Descendants(w + "t").Select(t => t.Value));
                builder.AppendLine(line);
                if (builder.Length > MaxTextChars) break;
            }

            var text = builder.ToString().Trim();
            var truncated = false;
            if (text.Length > MaxTextChars)
            {
                text = text[..MaxTextChars];
                truncated = true;
            }

            return new PreviewResult
            {
                Kind = PreviewKind.Text,
                Text = text.Length == 0 ? "(Das Dokument enthält keinen Text.)" : text,
                IsTruncated = truncated,
                Hint = truncated ? "Vorschau gekürzt." : "Word-Dokument (Textvorschau)"
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidDataException or System.Xml.XmlException)
        {
            return new PreviewResult { Kind = PreviewKind.Info, Hint = "Das DOCX-Dokument konnte nicht gelesen werden: " + ex.Message };
        }
    }

    private static PreviewResult LoadImage(FileSystemItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var info = new FileInfo(item.FullPath);
            if (!info.Exists) return new PreviewResult { Kind = PreviewKind.Info, Hint = "Die Datei wurde nicht gefunden." };
            if (info.Length > MaxImageBytes)
            {
                return new PreviewResult { Kind = PreviewKind.Info, Hint = "Das Bild ist zu groß für die Vorschau (Grenze: 96 MB)." };
            }

            var bytes = File.ReadAllBytes(item.FullPath);
            cancellationToken.ThrowIfCancellationRequested();
            using var memory = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.DecodePixelWidth = 720;
            bitmap.StreamSource = memory;
            bitmap.EndInit();
            bitmap.Freeze();
            cancellationToken.ThrowIfCancellationRequested();
            return new PreviewResult { Kind = PreviewKind.Image, Image = bitmap };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return new PreviewResult { Kind = PreviewKind.Info, Hint = "Das Bild konnte nicht als Vorschau geladen werden: " + ex.Message };
        }
    }
}
