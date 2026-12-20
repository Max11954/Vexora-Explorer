using System.Windows;
using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.Views;

/// <summary>Zeigt die Vexora-Dialoge und verbindet sie mit dem ViewModel.</summary>
public sealed class DialogService : IDialogService
{
    private readonly Func<Window?> _ownerProvider;
    private readonly UpdateService _updateService;
    private readonly ShellService _shellService;
    private Window? _owner;
    private ConflictAction? _conflictAll;

    public DialogService(Func<Window?> ownerProvider, UpdateService updateService, ShellService shellService)
    {
        _ownerProvider = ownerProvider;
        _updateService = updateService;
        _shellService = shellService;
    }

    public void AttachOwner(Window owner) => _owner = owner;

    private Window? CurrentOwner => _ownerProvider() ?? _owner;

    private bool? ShowDialog(Window dialog)
    {
        var owner = CurrentOwner;
        if (owner is not null && owner.IsLoaded && !ReferenceEquals(owner, dialog)) dialog.Owner = owner;
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog.ShowDialog();
    }

    public Task<string?> PromptTextAsync(string title, string message, string initialText, string confirmText, Func<string, string?>? validator = null)
    {
        var dialog = new InputWindow(title, message, initialText, confirmText, validator);
        ShowDialog(dialog);
        return Task.FromResult(dialog.InputText);
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Abbrechen", bool isDanger = false)
    {
        var dialog = new MessageWindow(title, message, confirmText, cancelText, isDanger, isError: false, isInfo: !isDanger);
        ShowDialog(dialog);
        return Task.FromResult(dialog.Result);
    }

    public Task ShowMessageAsync(string title, string message, bool isError = false)
    {
        var dialog = new MessageWindow(title, message, "OK", null, isDanger: false, isError: isError, isInfo: !isError);
        ShowDialog(dialog);
        return Task.CompletedTask;
    }

    public Task<ConflictAction> ResolveConflictAsync(string sourcePath, string targetPath)
    {
        if (_conflictAll is { } remembered) return Task.FromResult(remembered);
        var dialog = new ConflictWindow(sourcePath, targetPath);
        ShowDialog(dialog);
        if (dialog.ApplyToAll) _conflictAll = dialog.Result;
        return Task.FromResult(dialog.Result);
    }

    public void ResetConflictSession() => _conflictAll = null;

    public Task<string?> PickFolderColorAsync(string? currentHex, int folderCount)
    {
        var dialog = new ColorWindow(currentHex, ThemePalette.FolderColors, folderCount);
        ShowDialog(dialog);
        return Task.FromResult(dialog.Result);
    }

    public Task ShowPropertiesAsync(FileSystemItem item, Func<CancellationToken, Task<FolderStats>> statsProvider)
    {
        var dialog = new PropertiesWindow(item, statsProvider, _shellService);
        ShowDialog(dialog);
        return Task.CompletedTask;
    }

    public Task ShowSettingsAsync(AppSettings settings, Action onChanged)
    {
        var dialog = new SettingsWindow(settings, onChanged);
        ShowDialog(dialog);
        return Task.CompletedTask;
    }

    public Task ShowUpdateAsync()
    {
        var dialog = new UpdateWindow(_updateService);
        ShowDialog(dialog);
        return Task.CompletedTask;
    }
}
