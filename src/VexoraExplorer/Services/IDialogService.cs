using VexoraExplorer.Models;

namespace VexoraExplorer.Services;

/// <summary>Abstraktion für Dialoge, damit das ViewModel ohne Fenster testbar bleibt.</summary>
public interface IDialogService
{
    Task<string?> PromptTextAsync(string title, string message, string initialText, string confirmText, Func<string, string?>? validator = null);
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Abbrechen", bool isDanger = false);
    Task ShowMessageAsync(string title, string message, bool isError = false);
    Task<ConflictAction> ResolveConflictAsync(string sourcePath, string targetPath);
    void ResetConflictSession();
    Task<string?> PickFolderColorAsync(string? currentHex, int folderCount);
    Task ShowPropertiesAsync(FileSystemItem item, Func<CancellationToken, Task<FolderStats>> statsProvider);
    Task ShowSettingsAsync(AppSettings settings, Action onChanged);
    Task ShowUpdateAsync();
}
