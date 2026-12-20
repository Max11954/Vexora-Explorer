using System.Text;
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

    /// <summary>Macht aus Markdown-Releasenotes lesbaren Text mit Zeilenumbrüchen (für den Update-Dialog).</summary>
    public static string ToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return string.Empty;
        var result = new StringBuilder();
        var inCodeBlock = false;
        foreach (var rawLine in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                inCodeBlock = !inCodeBlock;
                continue;
            }
            if (inCodeBlock) continue;
            if (line.Length == 0)
            {
                result.Append('\n');
                continue;
            }
            if (line.All(c => c is '=' or '-' or '*' or '_' or ' ')) continue;

            var text = line.TrimStart('#', '>', ' ', '\t');
            var bullet = false;
            if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal))
            {
                text = text[2..].Trim();
                bullet = true;
            }
            text = Regex.Replace(text, @"!\[([^\]]*)\]\([^)]*\)", "$1");
            text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]*\)", "$1");
            text = text.Replace("**", string.Empty).Replace("__", string.Empty).Replace("`", string.Empty);
            text = Regex.Replace(text, @"\s+", " ").Trim();
            if (text.Length == 0) continue;
            result.Append(bullet ? "• " + text : text).Append('\n');
        }
        var plain = Regex.Replace(result.ToString(), @"\n{3,}", "\n\n").Trim();
        return plain;
    }

    /// <summary>Macht aus Markdown-Releasenotes eine kurze Textzeile (ohne Markdown-Zeichen).</summary>
    public static string Summarize(string? markdown, int maxLength = 180)
    {
        if (string.IsNullOrWhiteSpace(markdown) || maxLength <= 0) return string.Empty;
        var parts = ToPlainText(markdown)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.StartsWith("• ", StringComparison.Ordinal) ? line[2..] : line)
            .Where(line => line.Length > 0);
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
