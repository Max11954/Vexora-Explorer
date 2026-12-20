using System.Text.RegularExpressions;

namespace VexoraExplorer.Models;

/// <summary>Bereitet Release-Hinweise für Benachrichtigungen und den Update-Dialog auf.</summary>
public static class ReleaseNotes
{
    public static (string Title, string Body) BuildNotification(UpdateInfo info)
    {
        var title = Truncate($"Update {info.Version} verfügbar", 60);
        var summary = Summarize(info.Notes, 150);
        var body = string.IsNullOrEmpty(summary)
            ? "Öffnen Sie Vexora Explorer, um das Update zu installieren."
            : $"Öffnen Sie Vexora Explorer, um das Update zu installieren. Was ist neu: {summary}";
        return (title, Truncate(body, 250));
    }

    /// <summary>Macht aus Markdown-Releasenotes eine kurze Textzeile (ohne Markdown-Zeichen).</summary>
    public static string Summarize(string? markdown, int maxLength = 180)
    {
        if (string.IsNullOrWhiteSpace(markdown) || maxLength <= 0) return string.Empty;
        var parts = new List<string>();
        var total = 0;
        foreach (var rawLine in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("```", StringComparison.Ordinal)) continue;
            if (line.All(c => c is '=' or '-' or '*' or '_' or ' ')) continue;

            line = line.TrimStart('#', '>', ' ', '\t');
            if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                line = line[2..].Trim();
            }
            line = Regex.Replace(line, @"!\[([^\]]*)\]\([^)]*\)", "$1");
            line = Regex.Replace(line, @"\[([^\]]+)\]\([^)]*\)", "$1");
            line = line.Replace("**", string.Empty).Replace("__", string.Empty).Replace("`", string.Empty);
            line = Regex.Replace(line, @"\s+", " ").Trim();
            if (line.Length == 0) continue;

            parts.Add(line);
            total += line.Length + (parts.Count > 1 ? 3 : 0);
            if (total >= maxLength) break;
        }
        return Truncate(string.Join(" · ", parts), maxLength);
    }

    private static string Truncate(string text, int maxLength)
    {
        if (maxLength <= 0) return string.Empty;
        if (text.Length <= maxLength) return text;
        if (maxLength == 1) return "…";
        return text[..(maxLength - 1)].TrimEnd() + "…";
    }
}
