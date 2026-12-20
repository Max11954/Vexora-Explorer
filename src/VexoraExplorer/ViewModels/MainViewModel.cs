using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.ViewModels;

/// <summary>Zentrales ViewModel: hält Tabs, Seitenleiste, Auswahl, Vorschau und alle Befehle.</summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly FileSystemService _fileSystem;
    private readonly FileOperationService _operations;
    private readonly ShellService _shell;
    private readonly PreviewService _previewService;
    private readonly IDialogService _dialogs;

    private readonly List<FileSystemItem> _selectedItems = [];
    private readonly List<FileSystemItem> _allDrives = [];
    private readonly List<FileSystemItem> _networkDrives = [];
    private CancellationTokenSource? _navigationCts;
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _searchDebounceCts;
    private CancellationTokenSource? _operationCts;
    private CancellationTokenSource? _previewCts;
    private CancellationTokenSource? _flashCts;
    private CancellationTokenSource? _settingsSaveCts;

    private TabViewModel _activeTab;
    private FileSystemItem? _selectedItem;
    private int _selectionCount;
    private bool _isPreviewPaneVisible;
    private bool _isOperationActive;
    private string _operationTitle = string.Empty;
    private string _operationCurrentItem = string.Empty;
    private double _operationPercent;
    private bool _operationCanCancel;
    private string _statusOverride = string.Empty;
    private bool _isCurrentFavorite;
    private PreviewKind _previewKind = PreviewKind.Message;
    private string _previewMessage = "Wählen Sie eine Datei aus, um eine Vorschau zu sehen.";
    private string _previewHint = string.Empty;
    private string _previewText = string.Empty;
    private System.Windows.Media.ImageSource? _previewImage;
    private bool _appliedShowHidden;
    private bool _appliedShowExtensions;
    private bool _initialized;

    public MainViewModel(
        SettingsService settingsService,
        FileSystemService fileSystem,
        FileOperationService operations,
        ShellService shell,
        PreviewService previewService,
        IDialogService dialogs)
    {
        _settingsService = settingsService;
        _fileSystem = fileSystem;
        _operations = operations;
        _shell = shell;
        _previewService = previewService;
        _dialogs = dialogs;

        Settings = settingsService.Load();
        _appliedShowHidden = Settings.ShowHidden;
        _appliedShowExtensions = Settings.ShowExtensions;
        _isPreviewPaneVisible = Settings.ShowPreviewPane;

        SearchKindOptions =
        [
            new(SearchKindFilter.All, "Alle Typen"),
            new(SearchKindFilter.Folders, "Ordner"),
            new(SearchKindFilter.Documents, "Dokumente"),
            new(SearchKindFilter.Images, "Bilder"),
            new(SearchKindFilter.Videos, "Videos"),
            new(SearchKindFilter.Music, "Musik"),
            new(SearchKindFilter.Archives, "Archive")
        ];
        SearchDateOptions =
        [
            new(SearchDateFilter.Any, "Beliebiges Datum"),
            new(SearchDateFilter.Today, "Heute"),
            new(SearchDateFilter.Last7Days, "Letzte 7 Tage"),
            new(SearchDateFilter.Last30Days, "Letzte 30 Tage")
        ];
        SearchSizeOptions =
        [
            new(SearchSizeFilter.Any, "Beliebige Größe"),
            new(SearchSizeFilter.SmallerThan1Mb, "Kleiner als 1 MB"),
            new(SearchSizeFilter.Between1And100Mb, "1 MB bis 100 MB"),
            new(SearchSizeFilter.LargerThan100Mb, "Größer als 100 MB")
        ];

        QuickAccess = new ObservableCollection<NavItemViewModel>(
            SpecialPaths.GetQuickAccess().Select(q => new NavItemViewModel
            {
                Label = q.Label,
                Target = q.Path,
                Glyph = q.Glyph,
                Tooltip = q.Path
            }));
        TrashItem = new NavItemViewModel
        {
            Label = "Papierkorb",
            Target = SpecialPaths.RecycleBin,
            Glyph = "\uE74D",
            Tooltip = "Papierkorb in Windows öffnen"
        };

        NavigateCommand = new AsyncRelayCommand(p => NavigateAsync(p as string));
        BackCommand = new AsyncRelayCommand(_ => GoBackAsync(), _ => ActiveTab.CanGoBack);
        ForwardCommand = new AsyncRelayCommand(_ => GoForwardAsync(), _ => ActiveTab.CanGoForward);
        UpCommand = new AsyncRelayCommand(_ => GoUpAsync(), _ => !ActiveTab.IsThisPc);
        RefreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        NewTabCommand = new AsyncRelayCommand(_ => NewTabAsync());
        CloseTabCommand = new AsyncRelayCommand(p => CloseTabAsync(p as TabViewModel));
        SelectTabCommand = new RelayCommand(p => { if (p is TabViewModel tab) ActivateTab(tab); });
        NewWindowCommand = new RelayCommand(_ => OpenNewWindow());
        OpenItemCommand = new AsyncRelayCommand(_ => OpenSelectedAsync());
        OpenInNewTabCommand = new AsyncRelayCommand(_ => OpenSelectedFolderInNewTabAsync());
        OpenInNewWindowCommand = new RelayCommand(_ => OpenSelectedFolderInNewWindow());
        OpenInExplorerCommand = new RelayCommand(_ => OpenSelectionInExplorer());
        OpenTerminalCommand = new RelayCommand(_ => OpenTerminalHere());
        CopyCommand = new RelayCommand(_ => CopySelection(cut: false));
        CutCommand = new RelayCommand(_ => CopySelection(cut: true));
        PasteCommand = new AsyncRelayCommand(_ => PasteAsync());
        RenameCommand = new AsyncRelayCommand(_ => RenameSelectedAsync());
        DeleteCommand = new AsyncRelayCommand(_ => DeleteSelectedAsync(permanent: false));
        DeletePermanentlyCommand = new AsyncRelayCommand(_ => DeleteSelectedAsync(permanent: true));
        NewFolderCommand = new AsyncRelayCommand(_ => NewFolderAsync());
        NewTextDocumentCommand = new AsyncRelayCommand(_ => NewFileAsync(isTextDocument: true));
        NewFileCommand = new AsyncRelayCommand(_ => NewFileAsync(isTextDocument: false));
        OpenPropertiesCommand = new AsyncRelayCommand(_ => ShowPropertiesAsync());
        CopyPathCommand = new RelayCommand(_ => CopyPathToClipboard());
        ToggleFavoriteCommand = new RelayCommand(_ => ToggleFavorite(ActiveTab.CurrentPath));
        ToggleSelectedFavoriteCommand = new RelayCommand(_ => ToggleFavoriteOfSelection());
        ChooseFolderColorCommand = new AsyncRelayCommand(_ => ChooseFolderColorAsync());
        SetViewCommand = new RelayCommand(p => SetView(p?.ToString()));
        SetSortCommand = new RelayCommand(p => SetSortFieldFromText(p?.ToString()));
        SortByColumnCommand = new RelayCommand(p => SortByColumn(p?.ToString()));
        SetSortDirectionCommand = new RelayCommand(p => SetSortDirection(p?.ToString() == "Desc"));
        TogglePreviewCommand = new RelayCommand(_ => TogglePreview());
        RestartSearchCommand = new AsyncRelayCommand(_ => RestartSearchAsync());
        ResetFiltersCommand = new AsyncRelayCommand(_ => ResetFiltersAsync());
        ClearSearchCommand = new RelayCommand(_ => ClearSearch());
        ConnectNetworkCommand = new AsyncRelayCommand(_ => ConnectNetworkAsync());
        CancelOperationCommand = new RelayCommand(_ => CancelOperation(), _ => IsOperationActive && OperationCanCancel);
        SettingsCommand = new AsyncRelayCommand(_ => OpenSettingsAsync());
        CheckUpdatesCommand = new AsyncRelayCommand(_ => OpenUpdatesAsync());

        _activeTab = CreateTab();
        _activeTab.IsActive = true;
        Tabs.Add(_activeTab);
        RebuildSidebar();
    }

    public AppSettings Settings { get; }
    public ObservableCollection<TabViewModel> Tabs { get; } = [];
    public ObservableCollection<NavItemViewModel> Favorites { get; } = [];
    public ObservableCollection<NavItemViewModel> Frequent { get; } = [];
    public ObservableCollection<NavItemViewModel> QuickAccess { get; }
    public ObservableCollection<NavItemViewModel> Drives { get; } = [];
    public ObservableCollection<NavItemViewModel> NetworkItems { get; } = [];
    public NavItemViewModel TrashItem { get; }
    public IReadOnlyList<AccentOption> AccentOptions => ThemePalette.Accents;
    public IReadOnlyList<FolderColorOption> FolderColorOptions => ThemePalette.FolderColors;
    public IReadOnlyList<OptionItem<SearchKindFilter>> SearchKindOptions { get; }
    public IReadOnlyList<OptionItem<SearchDateFilter>> SearchDateOptions { get; }
    public IReadOnlyList<OptionItem<SearchSizeFilter>> SearchSizeOptions { get; }

    public TabViewModel ActiveTab
    {
        get => _activeTab;
        private set
        {
            if (ReferenceEquals(_activeTab, value)) return;
            _activeTab.IsActive = false;
            if (_activeTab.IsLoading || _activeTab.IsSearching)
            {
                CancelCurrentOperations();
                _activeTab.OperationVersion++;
                _activeTab.IsLoading = false;
                _activeTab.IsSearching = false;
                if (_activeTab.Items.Count == 0)
                {
                    _activeTab.EmptyTitle = "Laden abgebrochen";
                    _activeTab.EmptyHint = "Drücken Sie F5, um den Ordner zu aktualisieren.";
                    _activeTab.RaiseItemsState();
                }
            }
            _activeTab = value;
            _activeTab.IsActive = true;
            OnPropertyChanged();
            ClearSelection();
            _searchDebounceCts?.Cancel();
            UpdateSidebarActive();
            IsCurrentFavorite = IsFavorite(ActiveTab.CurrentPath);
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(StatusText));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public FileSystemItem? SelectedItem
    {
        get => _selectedItem;
        private set
        {
            if (SetProperty(ref _selectedItem, value))
            {
                OnPropertyChanged(nameof(HasSingleSelection));
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public int SelectionCount => _selectionCount;
    public bool HasSelection => _selectionCount > 0;
    public bool HasSingleSelection => _selectionCount == 1 && _selectedItem is not null;
    public string WindowTitle => "Vexora Explorer";
    public string StatusText
    {
        get
        {
            if (!string.IsNullOrEmpty(_statusOverride)) return _statusOverride;
            string text;
            if (ActiveTab.IsSearchMode)
            {
                text = ActiveTab.IsSearching
                    ? $"Suche läuft… {ActiveTab.Items.Count:N0} Treffer"
                    : $"{ActiveTab.Items.Count:N0} Treffer";
                if (ActiveTab.SearchLimitReached) text += " · Limit von 5.000 Treffern erreicht";
            }
            else if (ActiveTab.IsLoading)
            {
                text = $"Wird geladen… {ActiveTab.Items.Count:N0} Elemente";
            }
            else
            {
                text = FileFormatting.FormatCount(ActiveTab.Items.Count);
            }
            if (_selectionCount > 0) text += $"  ·  {_selectionCount} ausgewählt";
            if (ActiveTab.IsSearchMode && _selectionCount == 0) text += $"  ·  Suche in „{SpecialPaths.GetDisplayName(ActiveTab.CurrentPath)}“";
            return text;
        }
    }

    public bool IsPreviewPaneVisible
    {
        get => _isPreviewPaneVisible;
        private set => SetProperty(ref _isPreviewPaneVisible, value);
    }

    public bool IsOperationActive
    {
        get => _isOperationActive;
        private set { if (SetProperty(ref _isOperationActive, value)) CommandManager.InvalidateRequerySuggested(); }
    }

    public string OperationTitle { get => _operationTitle; private set => SetProperty(ref _operationTitle, value); }
    public string OperationCurrentItem { get => _operationCurrentItem; private set => SetProperty(ref _operationCurrentItem, value); }
    public double OperationPercent { get => _operationPercent; private set { if (SetProperty(ref _operationPercent, value)) OnPropertyChanged(nameof(OperationPercentText)); } }
    public string OperationPercentText => $"{OperationPercent:0} %";
    public bool OperationCanCancel { get => _operationCanCancel; private set { if (SetProperty(ref _operationCanCancel, value)) CommandManager.InvalidateRequerySuggested(); } }
    public bool IsCurrentFavorite { get => _isCurrentFavorite; private set { if (SetProperty(ref _isCurrentFavorite, value)) OnPropertyChanged(nameof(FavoriteGlyph)); } }
    public string FavoriteGlyph => IsCurrentFavorite ? "\uE735" : "\uE734";

    public PreviewKind PreviewKind => _previewKind;
    public bool IsPreviewImage => _previewKind == PreviewKind.Image;
    public bool IsPreviewText => _previewKind == PreviewKind.Text;
    public bool IsPreviewMessage => _previewKind == PreviewKind.Message || _previewKind == PreviewKind.Info || _previewKind == PreviewKind.None;
    public string PreviewMessage { get => _previewMessage; private set { if (SetProperty(ref _previewMessage, value)) OnPropertyChanged(nameof(PreviewMessage)); } }
    public string PreviewHint { get => _previewHint; private set { if (SetProperty(ref _previewHint, value)) OnPropertyChanged(nameof(PreviewHint)); } }
    public string PreviewText { get => _previewText; private set { if (SetProperty(ref _previewText, value)) OnPropertyChanged(nameof(PreviewText)); } }
    public System.Windows.Media.ImageSource? PreviewImage { get => _previewImage; private set { if (SetProperty(ref _previewImage, value)) OnPropertyChanged(nameof(PreviewImage)); } }

    public AsyncRelayCommand NavigateCommand { get; }
    public AsyncRelayCommand BackCommand { get; }
    public AsyncRelayCommand ForwardCommand { get; }
    public AsyncRelayCommand UpCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand NewTabCommand { get; }
    public AsyncRelayCommand CloseTabCommand { get; }
    public RelayCommand SelectTabCommand { get; }
    public RelayCommand NewWindowCommand { get; }
    public AsyncRelayCommand OpenItemCommand { get; }
    public AsyncRelayCommand OpenInNewTabCommand { get; }
    public RelayCommand OpenInNewWindowCommand { get; }
    public RelayCommand OpenInExplorerCommand { get; }
    public RelayCommand OpenTerminalCommand { get; }
    public RelayCommand CopyCommand { get; }
    public RelayCommand CutCommand { get; }
    public AsyncRelayCommand PasteCommand { get; }
    public AsyncRelayCommand RenameCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand DeletePermanentlyCommand { get; }
    public AsyncRelayCommand NewFolderCommand { get; }
    public AsyncRelayCommand NewTextDocumentCommand { get; }
    public AsyncRelayCommand NewFileCommand { get; }
    public AsyncRelayCommand OpenPropertiesCommand { get; }
    public RelayCommand CopyPathCommand { get; }
    public RelayCommand ToggleFavoriteCommand { get; }
    public RelayCommand ToggleSelectedFavoriteCommand { get; }
    public AsyncRelayCommand ChooseFolderColorCommand { get; }
    public RelayCommand SetViewCommand { get; }
    public RelayCommand SetSortCommand { get; }
    public RelayCommand SortByColumnCommand { get; }
    public RelayCommand SetSortDirectionCommand { get; }
    public RelayCommand TogglePreviewCommand { get; }
    public AsyncRelayCommand RestartSearchCommand { get; }
    public AsyncRelayCommand ResetFiltersCommand { get; }
    public RelayCommand ClearSearchCommand { get; }
    public AsyncRelayCommand ConnectNetworkCommand { get; }
    public RelayCommand CancelOperationCommand { get; }
    public AsyncRelayCommand SettingsCommand { get; }
    public AsyncRelayCommand CheckUpdatesCommand { get; }

    /// <summary>Wird ausgelöst, wenn ein Element nach dem Neuladen ausgewählt werden soll.</summary>
    public event Action<string>? SelectItemRequested;

    /// <summary>Wird ausgelöst, wenn das letzte Fenster/Tab geschlossen werden soll.</summary>
    public event Action? CloseRequested;

    // ---------------------------------------------------------------------
    // Initialisierung und Navigation
    // ---------------------------------------------------------------------

    public async Task InitializeAsync(string? initialPath = null)
    {
        if (_initialized) return;
        _initialized = true;
        await RefreshDrivesAsync();

        var start = SpecialPaths.UserProfile;
        var argument = (initialPath ?? string.Empty).Trim().Trim('"');
        if (argument.Length > 0)
        {
            try
            {
                var resolved = SpecialPaths.Resolve(argument);
                if (File.Exists(resolved))
                {
                    _shell.OpenWithDefaultProgram(resolved);
                    resolved = Path.GetDirectoryName(resolved) ?? SpecialPaths.UserProfile;
                }
                if (Directory.Exists(resolved) || SpecialPaths.IsPseudoPath(resolved)) start = resolved;
            }
            catch (Exception ex) when (ex is FileOperationException or ArgumentException or NotSupportedException or PathTooLongException)
            {
            }
        }
        else if (Settings.StartupMode == "Last" && Directory.Exists(Settings.LastFolder))
        {
            start = Settings.LastFolder;
        }

        await NavigateAsync(start, ActiveTab, addHistory: false, trackUsage: false);
    }

    private TabViewModel CreateTab()
    {
        var tab = new TabViewModel
        {
            ViewMode = Settings.DefaultViewMode,
            SortField = Settings.DefaultSortField,
            SortDescending = Settings.DefaultSortDescending
        };
        tab.PropertyChanged += OnTabPropertyChanged;
        return tab;
    }

    private void OnTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not TabViewModel tab || e.PropertyName != nameof(TabViewModel.SearchText)) return;
        if (tab.SuppressSearchHandling || !ReferenceEquals(tab, ActiveTab)) return;
        _ = DebounceSearchAsync(tab);
    }

    public void ActivateTab(TabViewModel tab)
    {
        if (!Tabs.Contains(tab)) return;
        ActiveTab = tab;
    }

    public async Task NewTabAsync()
    {
        var previous = ActiveTab;
        var target = !SpecialPaths.IsPseudoPath(previous.CurrentPath) && Directory.Exists(previous.CurrentPath)
            ? previous.CurrentPath
            : SpecialPaths.UserProfile;
        var tab = CreateTab();
        Tabs.Add(tab);
        ActiveTab = tab;
        await NavigateAsync(target, tab, addHistory: false, trackUsage: true);
    }

    public Task CloseTabAsync(TabViewModel? tab)
    {
        if (tab is null || !Tabs.Contains(tab)) return Task.CompletedTask;
        if (IsOperationActive)
        {
            SetStatusFlash("Während eines laufenden Vorgangs können Tabs nicht geschlossen werden.");
            return Task.CompletedTask;
        }
        var index = Tabs.IndexOf(tab);
        var wasActive = ReferenceEquals(tab, ActiveTab);
        Tabs.Remove(tab);
        if (Tabs.Count == 0)
        {
            var replacement = CreateTab();
            Tabs.Add(replacement);
            ActiveTab = replacement;
            CloseRequested?.Invoke();
            return Task.CompletedTask;
        }
        if (wasActive)
        {
            ActivateTab(Tabs[Math.Min(index, Tabs.Count - 1)]);
        }
        return Task.CompletedTask;
    }

    private void OpenNewWindow()
    {
        try
        {
            var path = !SpecialPaths.IsPseudoPath(ActiveTab.CurrentPath) && Directory.Exists(ActiveTab.CurrentPath)
                ? ActiveTab.CurrentPath
                : null;
            _shell.OpenNewWindow(path);
        }
        catch (FileOperationException ex)
        {
            _ = _dialogs.ShowMessageAsync("Neues Fenster", ex.Message, true);
        }
    }

    public async Task NavigateAsync(string? rawPath, TabViewModel? tab = null, bool addHistory = true, bool fromHistory = false, bool trackUsage = true)
    {
        tab ??= ActiveTab;
        if (!ReferenceEquals(tab, ActiveTab)) ActivateTab(tab);

        if (SpecialPaths.IsRecycleBin(rawPath))
        {
            try
            {
                _shell.OpenRecycleBin();
                SetStatusFlash("Papierkorb in Windows geöffnet.");
            }
            catch (FileOperationException ex)
            {
                await _dialogs.ShowMessageAsync("Papierkorb", ex.Message, true);
            }
            return;
        }

        string target;
        try
        {
            target = SpecialPaths.Resolve(rawPath, tab.CurrentPath);
            if (!SpecialPaths.IsPseudoPath(target) && !SpecialPaths.IsRecycleBin(target) && File.Exists(target))
            {
                _shell.OpenWithDefaultProgram(target);
                return;
            }
        }
        catch (Exception ex) when (ex is FileOperationException or ArgumentException or NotSupportedException or PathTooLongException)
        {
            await _dialogs.ShowMessageAsync("Pfad ungültig", ex.Message, true);
            return;
        }

        if (!SpecialPaths.IsPseudoPath(target) && !Directory.Exists(target))
        {
            await _dialogs.ShowMessageAsync("Ordner nicht gefunden", $"Der Ordner „{target}“ wurde nicht gefunden. Prüfen Sie den Pfad oder ob das Laufwerk verbunden ist.", true);
            return;
        }

        var previous = tab.CurrentPath;
        if (addHistory && !string.IsNullOrWhiteSpace(previous) && !string.Equals(previous, target, StringComparison.OrdinalIgnoreCase))
        {
            tab.BackStack.Add(previous);
            tab.ForwardStack.Clear();
            tab.RaiseHistoryState();
        }

        _searchDebounceCts?.Cancel();
        _navigationCts?.Cancel();
        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _navigationCts = cts;
        tab.OperationVersion++;
        var version = tab.OperationVersion;

        tab.SuppressSearchHandling = true;
        tab.SearchText = string.Empty;
        tab.SuppressSearchHandling = false;
        tab.IsSearchMode = false;
        tab.IsSearching = false;
        tab.SearchLimitReached = false;
        tab.IsLoading = true;
        tab.Items.ClearSilent();
        tab.CurrentPath = target;
        tab.Title = SpecialPaths.GetDisplayName(target);
        tab.EmptyTitle = "Dieser Ordner ist leer";
        tab.EmptyHint = "Erstellen Sie eine neue Datei oder ziehen Sie Elemente hierher.";
        tab.EmptyGlyph = target.Equals(SpecialPaths.Network, StringComparison.OrdinalIgnoreCase) ? "\uE968" : "\uE8B7";
        tab.RaiseItemsState();
        ClearSelection();
        UpdateSidebarActive();
        IsCurrentFavorite = IsFavorite(target);
        OnPropertyChanged(nameof(StatusText));

        if (target.Equals(SpecialPaths.ThisPc, StringComparison.OrdinalIgnoreCase))
        {
            tab.IsLoading = false;
            tab.Items.ReplaceAll(FileSystemSorter.SortDrives(_allDrives));
            tab.EmptyTitle = "Keine Laufwerke gefunden";
            tab.EmptyHint = "Es sind keine Laufwerke verfügbar.";
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
            return;
        }

        if (target.Equals(SpecialPaths.Network, StringComparison.OrdinalIgnoreCase))
        {
            tab.IsLoading = false;
            tab.Items.ReplaceAll(FileSystemSorter.SortDrives(_networkDrives));
            tab.EmptyTitle = "Keine Netzwerkfreigaben verbunden";
            tab.EmptyHint = "Öffnen Sie eine Freigabe über „Netzwerkadresse öffnen“, zum Beispiel \\\\server\\freigabe.";
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
            return;
        }

        if (trackUsage)
        {
            TrackFolderUsage(target);
            Settings.LastFolder = target;
            ScheduleSettingsSave();
            RebuildSidebar();
        }

        await LoadFolderCoreAsync(tab, target, cts.Token, version);
    }

    private async Task LoadFolderCoreAsync(TabViewModel tab, string path, CancellationToken token, int version)
    {
        var progress = new Progress<IReadOnlyList<FileSystemItem>>(batch =>
        {
            if (token.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab) || !tab.IsLoading) return;
            ApplyFolderColors(batch);
            tab.Items.AddRange(batch);
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
        });

        try
        {
            await _fileSystem.LoadDirectoryAsync(path, Settings.ShowHidden, Settings.ShowExtensions, progress, token);
            if (token.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab)) return;
            tab.IsLoading = false;
            ApplySortTo(tab);
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
        }
        catch (OperationCanceledException)
        {
        }
        catch (FileOperationException ex)
        {
            if (token.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab)) return;
            tab.IsLoading = false;
            tab.Items.ClearSilent();
            tab.EmptyTitle = "Ordner konnte nicht geöffnet werden";
            tab.EmptyHint = ex.Message;
            tab.EmptyGlyph = "\uE783";
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
            await _dialogs.ShowMessageAsync("Ordner konnte nicht geöffnet werden", ex.Message, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            if (token.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab)) return;
            tab.IsLoading = false;
            tab.Items.ClearSilent();
            tab.EmptyTitle = "Ordner konnte nicht geöffnet werden";
            tab.EmptyHint = "Unerwarteter Fehler: " + ex.Message;
            tab.RaiseItemsState();
            await _dialogs.ShowMessageAsync("Ordner konnte nicht geöffnet werden", ex.Message, true);
        }
    }

    private async Task GoBackAsync()
    {
        var tab = ActiveTab;
        if (!tab.CanGoBack) return;
        var target = tab.BackStack[^1];
        tab.BackStack.RemoveAt(tab.BackStack.Count - 1);
        tab.ForwardStack.Add(tab.CurrentPath);
        tab.RaiseHistoryState();
        await NavigateAsync(target, tab, addHistory: false, fromHistory: true);
    }

    private async Task GoForwardAsync()
    {
        var tab = ActiveTab;
        if (!tab.CanGoForward) return;
        var target = tab.ForwardStack[^1];
        tab.ForwardStack.RemoveAt(tab.ForwardStack.Count - 1);
        tab.BackStack.Add(tab.CurrentPath);
        tab.RaiseHistoryState();
        await NavigateAsync(target, tab, addHistory: false, fromHistory: true);
    }

    private async Task GoUpAsync()
    {
        if (ActiveTab.IsThisPc) return;
        await NavigateAsync(SpecialPaths.GetParent(ActiveTab.CurrentPath));
    }

    private async Task RefreshAsync()
    {
        await RefreshDrivesAsync();
        if (ActiveTab.IsSearchMode && ActiveTab.CanSearch)
        {
            await StartSearchAsync(ActiveTab, ActiveTab.SearchText, ActiveTab.SearchKind, ActiveTab.SearchDate, ActiveTab.SearchSize);
        }
        else
        {
            await NavigateAsync(ActiveTab.CurrentPath, ActiveTab, addHistory: false, trackUsage: false);
        }
        SetStatusFlash("Aktualisiert.");
    }

    private async Task RefreshDrivesAsync()
    {
        try
        {
            var drives = await _fileSystem.GetDrivesAsync();
            _allDrives.Clear();
            _allDrives.AddRange(drives);
            _networkDrives.Clear();
            _networkDrives.AddRange(drives.Where(d => d.IsNetworkDrive));
            RebuildDrivesSidebar();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void CancelCurrentOperations()
    {
        _searchDebounceCts?.Cancel();
        _navigationCts?.Cancel();
        _searchCts?.Cancel();
    }

    // ---------------------------------------------------------------------
    // Suche
    // ---------------------------------------------------------------------

    private async Task DebounceSearchAsync(TabViewModel tab)
    {
        _searchDebounceCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchDebounceCts = cts;
        var text = tab.SearchText;

        if (string.IsNullOrWhiteSpace(text))
        {
            await ExitSearchAsync(tab);
            return;
        }
        if (!tab.CanSearch || Settings.StartupMode == "DisabledSearch") return;

        try
        {
            await Task.Delay(320, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested || !ReferenceEquals(tab, ActiveTab) || tab.SearchText != text) return;
        await StartSearchAsync(tab, text, tab.SearchKind, tab.SearchDate, tab.SearchSize);
    }

    private async Task ExitSearchAsync(TabViewModel tab)
    {
        if (!tab.IsSearchMode && !tab.IsSearching) return;
        if (!ReferenceEquals(tab, ActiveTab)) return;
        _searchCts?.Cancel();
        tab.OperationVersion++;
        tab.IsSearching = false;
        tab.IsSearchMode = false;
        tab.SearchLimitReached = false;
        await NavigateAsync(tab.CurrentPath, tab, addHistory: false, trackUsage: false);
    }

    private async Task StartSearchAsync(TabViewModel tab, string text, SearchKindFilter kind, SearchDateFilter date, SearchSizeFilter size)
    {
        if (string.IsNullOrWhiteSpace(text) || !tab.CanSearch || !ReferenceEquals(tab, ActiveTab)) return;
        if (IsOperationActive || !Directory.Exists(tab.CurrentPath)) return;

        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        _searchDebounceCts?.Cancel();
        tab.OperationVersion++;
        var version = tab.OperationVersion;

        tab.IsLoading = false;
        tab.IsSearching = true;
        tab.IsSearchMode = true;
        tab.SearchLimitReached = false;
        tab.Items.ClearSilent();
        tab.EmptyTitle = "Keine Treffer";
        tab.EmptyHint = "Passen Sie den Suchbegriff oder die Filter an.";
        tab.EmptyGlyph = "\uE721";
        tab.RaiseItemsState();
        tab.RaiseSearchState();
        ClearSelection();
        OnPropertyChanged(nameof(StatusText));

        var query = new SearchQuery
        {
            Text = text,
            Kind = kind,
            Date = date,
            Size = size,
            IncludeSubfolders = Settings.SearchSubfolders
        };
        var searchRoot = tab.CurrentPath;

        var progress = new Progress<IReadOnlyList<FileSystemItem>>(batch =>
        {
            if (cts.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab) || !tab.IsSearching || !tab.IsSearchMode) return;
            ApplyFolderColors(batch);
            tab.Items.AddRange(batch);
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
        });

        try
        {
            var outcome = await _fileSystem.SearchAsync(searchRoot, query, Settings.ShowHidden, Settings.ShowExtensions, progress, cts.Token);
            if (cts.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab) || !tab.IsSearchMode) return;
            tab.IsSearching = false;
            tab.SearchLimitReached = outcome.LimitReached;
            ApplySortTo(tab);
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
        }
        catch (OperationCanceledException)
        {
        }
        catch (FileOperationException ex)
        {
            if (cts.IsCancellationRequested || tab.OperationVersion != version || !ReferenceEquals(tab, ActiveTab)) return;
            tab.IsSearching = false;
            tab.Items.ClearSilent();
            tab.EmptyTitle = "Suche nicht möglich";
            tab.EmptyHint = ex.Message;
            tab.EmptyGlyph = "\uE783";
            tab.RaiseItemsState();
            OnPropertyChanged(nameof(StatusText));
        }
        finally
        {
            if (ReferenceEquals(_searchCts, cts)) _searchCts = null;
        }
    }

    public void NotifySearchSettingsChanged()
    {
        ScheduleSettingsSave();
        _ = RestartSearchAsync();
    }

    private async Task RestartSearchAsync()
    {
        var tab = ActiveTab;
        if (!tab.IsSearchMode || string.IsNullOrWhiteSpace(tab.SearchText) || !tab.CanSearch) return;
        await StartSearchAsync(tab, tab.SearchText, tab.SearchKind, tab.SearchDate, tab.SearchSize);
    }

    private async Task ResetFiltersAsync()
    {
        var tab = ActiveTab;
        tab.SearchKind = SearchKindFilter.All;
        tab.SearchDate = SearchDateFilter.Any;
        tab.SearchSize = SearchSizeFilter.Any;
        if (tab.IsSearchMode && !string.IsNullOrWhiteSpace(tab.SearchText)) await RestartSearchAsync();
    }

    private void ClearSearch()
    {
        if (ActiveTab.SearchText.Length == 0)
        {
            if (ActiveTab.IsSearchMode) _ = ExitSearchAsync(ActiveTab);
            return;
        }
        ActiveTab.SearchText = string.Empty;
    }

    // ---------------------------------------------------------------------
    // Sortierung und Ansicht
    // ---------------------------------------------------------------------

    private void ApplySortTo(TabViewModel tab)
    {
        List<FileSystemItem> sorted;
        if (tab.IsThisPc) sorted = FileSystemSorter.SortDrives(tab.Items);
        else if (tab.IsNetworkView) sorted = FileSystemSorter.SortDrives(tab.Items);
        else sorted = FileSystemSorter.Sort(tab.Items, tab.SortField, tab.SortDescending);
        tab.Items.ReplaceAll(sorted);
    }

    private void SetView(string? text)
    {
        if (!Enum.TryParse<ViewMode>(text, true, out var mode)) return;
        ActiveTab.ViewMode = mode;
        Settings.DefaultViewMode = mode;
        ScheduleSettingsSave();
    }

    private void SetSortFieldFromText(string? text)
    {
        if (!TryParseSortField(text, out var field)) return;
        ActiveTab.SortField = field;
        ApplySortTo(ActiveTab);
        SaveDefaultSort();
    }

    private void SortByColumn(string? text)
    {
        if (!TryParseSortField(text, out var field)) return;
        if (ActiveTab.SortField == field) ActiveTab.SortDescending = !ActiveTab.SortDescending;
        else
        {
            ActiveTab.SortField = field;
            ActiveTab.SortDescending = false;
        }
        ApplySortTo(ActiveTab);
        SaveDefaultSort();
    }

    private void SetSortDirection(bool descending)
    {
        ActiveTab.SortDescending = descending;
        ApplySortTo(ActiveTab);
        SaveDefaultSort();
    }

    private void SaveDefaultSort()
    {
        Settings.DefaultSortField = ActiveTab.SortField;
        Settings.DefaultSortDescending = ActiveTab.SortDescending;
        ScheduleSettingsSave();
    }

    private static bool TryParseSortField(string? text, out SortField field)
    {
        switch ((text ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "name": field = SortField.Name; return true;
            case "size": field = SortField.Size; return true;
            case "type": field = SortField.Type; return true;
            case "date":
            case "datemodified": field = SortField.DateModified; return true;
            default: field = SortField.Name; return false;
        }
    }

    private void TogglePreview()
    {
        Settings.ShowPreviewPane = !Settings.ShowPreviewPane;
        IsPreviewPaneVisible = Settings.ShowPreviewPane;
        ScheduleSettingsSave();
        _ = UpdatePreviewAsync();
    }

    // ---------------------------------------------------------------------
    // Auswahl, Vorschau und Status
    // ---------------------------------------------------------------------

    public void UpdateSelection(IList<FileSystemItem> selected)
    {
        _selectedItems.Clear();
        _selectedItems.AddRange(selected);
        _selectionCount = _selectedItems.Count;
        SelectedItem = _selectionCount == 1 ? _selectedItems[0] : null;
        OnPropertyChanged(nameof(SelectionCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasSingleSelection));
        OnPropertyChanged(nameof(StatusText));
        CommandManager.InvalidateRequerySuggested();
        _ = UpdatePreviewAsync();
    }

    private void ClearSelection()
    {
        if (_selectedItems.Count == 0 && SelectedItem is null && _selectionCount == 0) return;
        _selectedItems.Clear();
        _selectionCount = 0;
        SelectedItem = null;
        OnPropertyChanged(nameof(SelectionCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasSingleSelection));
        OnPropertyChanged(nameof(StatusText));
        _ = UpdatePreviewAsync();
    }

    private async Task UpdatePreviewAsync()
    {
        _previewCts?.Cancel();
        if (!IsPreviewPaneVisible) return;

        if (_selectionCount == 0)
        {
            SetPreview(PreviewKind.Message, "Wählen Sie eine Datei aus, um eine Vorschau zu sehen.",
                "Bilder, Textdateien und DOCX-Dokumente werden direkt in Vexora Explorer angezeigt.");
            return;
        }
        if (_selectionCount > 1)
        {
            SetPreview(PreviewKind.Message, $"{_selectionCount} Elemente ausgewählt", "Wählen Sie genau ein Element für die Vorschau aus.");
            return;
        }

        var item = _selectedItems[0];
        if (item.IsFolder)
        {
            SetPreview(PreviewKind.Message, "Ordner", "Wählen Sie eine Datei aus, um ihren Inhalt anzuzeigen.");
            return;
        }

        SetPreview(PreviewKind.Message, "Vorschau wird geladen…", string.Empty);
        var cts = new CancellationTokenSource();
        _previewCts = cts;
        try
        {
            var result = await _previewService.LoadAsync(item, cts.Token);
            if (cts.IsCancellationRequested || !ReferenceEquals(SelectedItem, item)) return;
            ApplyPreviewResult(result);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            if (!cts.IsCancellationRequested && ReferenceEquals(SelectedItem, item))
            {
                SetPreview(PreviewKind.Message, "Vorschau nicht verfügbar", ex.Message);
            }
        }
    }

    private void ApplyPreviewResult(PreviewResult result)
    {
        _previewKind = result.Kind;
        _previewText = result.Text;
        _previewImage = result.Image;
        if (result.Kind == PreviewKind.Text)
        {
            _previewMessage = string.Empty;
            _previewHint = result.Hint ?? string.Empty;
        }
        else if (result.Kind == PreviewKind.Image)
        {
            _previewMessage = string.Empty;
            _previewHint = "Bildvorschau";
        }
        else
        {
            _previewMessage = string.IsNullOrWhiteSpace(result.Hint) ? "Keine Vorschau verfügbar." : result.Hint;
            _previewHint = string.Empty;
        }
        RaiseAllPreviewProperties();
    }

    private void SetPreview(PreviewKind kind, string message, string hint)
    {
        _previewKind = kind;
        _previewMessage = message;
        _previewHint = hint;
        _previewText = string.Empty;
        _previewImage = null;
        RaiseAllPreviewProperties();
    }

    private void RaiseAllPreviewProperties()
    {
        OnPropertyChanged(nameof(PreviewKind));
        OnPropertyChanged(nameof(IsPreviewImage));
        OnPropertyChanged(nameof(IsPreviewText));
        OnPropertyChanged(nameof(IsPreviewMessage));
        OnPropertyChanged(nameof(PreviewMessage));
        OnPropertyChanged(nameof(PreviewHint));
        OnPropertyChanged(nameof(PreviewText));
        OnPropertyChanged(nameof(PreviewImage));
    }

    public void SetStatusFlash(string message)
    {
        _flashCts?.Cancel();
        var cts = new CancellationTokenSource();
        _flashCts = cts;
        _statusOverride = message;
        OnPropertyChanged(nameof(StatusText));
        _ = ClearFlashAsync(cts);
    }

    private async Task ClearFlashAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(4500, cts.Token);
            if (ReferenceEquals(_flashCts, cts) && string.IsNullOrEmpty(_statusOverride) == false)
            {
                _statusOverride = string.Empty;
                OnPropertyChanged(nameof(StatusText));
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    // ---------------------------------------------------------------------
    // Öffnen und Shell-Aktionen
    // ---------------------------------------------------------------------

    public async Task OpenItemAsync(FileSystemItem? item)
    {
        if (item is null) return;
        try
        {
            if (item.IsFolder)
            {
                await NavigateAsync(item.FullPath);
            }
            else
            {
                _shell.OpenWithDefaultProgram(item.FullPath);
            }
        }
        catch (FileOperationException ex)
        {
            await _dialogs.ShowMessageAsync("Öffnen nicht möglich", ex.Message, true);
        }
    }

    private async Task OpenSelectedAsync()
    {
        if (_selectedItems.Count == 0) return;
        if (_selectedItems.Count == 1)
        {
            await OpenItemAsync(_selectedItems[0]);
            return;
        }

        string? firstFolder = null;
        foreach (var item in _selectedItems.ToList())
        {
            if (item.IsFolder)
            {
                firstFolder ??= item.FullPath;
                continue;
            }
            try
            {
                _shell.OpenWithDefaultProgram(item.FullPath);
            }
            catch (FileOperationException ex)
            {
                await _dialogs.ShowMessageAsync("Öffnen nicht möglich", ex.Message, true);
            }
        }
        if (firstFolder is not null) await NavigateAsync(firstFolder);
    }

    private async Task OpenSelectedFolderInNewTabAsync()
    {
        var folder = _selectedItems.FirstOrDefault(i => i.IsFolder);
        if (folder is null)
        {
            SetStatusFlash("Wählen Sie einen Ordner aus.");
            return;
        }
        var tab = CreateTab();
        Tabs.Add(tab);
        ActiveTab = tab;
        await NavigateAsync(folder.FullPath, tab, addHistory: false, trackUsage: true);
    }

    private void OpenSelectedFolderInNewWindow()
    {
        var folder = _selectedItems.FirstOrDefault(i => i.IsFolder);
        if (folder is null)
        {
            SetStatusFlash("Wählen Sie einen Ordner aus.");
            return;
        }
        try
        {
            _shell.OpenNewWindow(folder.FullPath);
        }
        catch (FileOperationException ex)
        {
            _ = _dialogs.ShowMessageAsync("Neues Fenster", ex.Message, true);
        }
    }

    private void OpenSelectionInExplorer()
    {
        try
        {
            var target = _selectedItems.Count > 0 ? _selectedItems[0].FullPath : ActiveTab.CurrentPath;
            if (SpecialPaths.IsPseudoPath(target))
            {
                _shell.OpenShellFolder(target.Equals(SpecialPaths.ThisPc, StringComparison.OrdinalIgnoreCase) ? "shell:MyComputerFolder" : "shell:NetworkPlacesFolder");
            }
            else if (!string.IsNullOrWhiteSpace(target))
            {
                _shell.OpenInWindowsExplorer(target);
            }
        }
        catch (FileOperationException ex)
        {
            _ = _dialogs.ShowMessageAsync("Windows Explorer", ex.Message, true);
        }
    }

    private void OpenTerminalHere()
    {
        var path = ActiveTab.CurrentPath;
        if (SpecialPaths.IsPseudoPath(path) || !Directory.Exists(path))
        {
            SetStatusFlash("Ein Terminal kann nur in einem geöffneten Ordner gestartet werden.");
            return;
        }
        try
        {
            _shell.OpenTerminal(path);
        }
        catch (FileOperationException ex)
        {
            _ = _dialogs.ShowMessageAsync("Terminal", ex.Message, true);
        }
    }

    private async Task ShowPropertiesAsync()
    {
        FileSystemItem? item = SelectedItem;
        if (item is null)
        {
            if (ActiveTab.IsSearchMode || ActiveTab.IsThisPc || ActiveTab.IsNetworkView)
            {
                SetStatusFlash("Wählen Sie ein Element aus, um seine Eigenschaften anzuzeigen.");
                return;
            }
            var info = new DirectoryInfo(ActiveTab.CurrentPath);
            if (!info.Exists)
            {
                SetStatusFlash("Der Ordner wurde nicht gefunden.");
                return;
            }
            item = FileSystemService.TryBuildItem(info, showExtensions: true);
        }
        if (item is null) return;
        await _dialogs.ShowPropertiesAsync(item, ct => item.IsFolder && !item.IsDrive
            ? _fileSystem.GetFolderStatsAsync(item.FullPath, ct)
            : Task.FromResult(new FolderStats(item.IsDrive ? Math.Max(0, item.TotalSize - item.FreeSpace) : item.SizeBytes, 0, 0)));
    }

    private void CopyPathToClipboard()
    {
        var paths = _selectedItems.Count > 0 ? _selectedItems.Select(i => i.FullPath).ToList() : [ActiveTab.CurrentPath];
        paths = paths.Where(p => !string.IsNullOrWhiteSpace(p) && !SpecialPaths.IsPseudoPath(p)).ToList();
        if (paths.Count == 0) return;
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, paths));
            SetStatusFlash(paths.Count == 1 ? "Pfad kopiert." : $"{paths.Count} Pfade kopiert.");
        }
        catch (Exception ex) when (ex is COMException or ExternalException or InvalidOperationException)
        {
            _ = _dialogs.ShowMessageAsync("Zwischenablage", "Der Pfad konnte nicht kopiert werden: " + ex.Message, true);
        }
    }

    // ---------------------------------------------------------------------
    // Zwischenablage, Kopieren, Verschieben, Drag-and-drop
    // ---------------------------------------------------------------------

    private void CopySelection(bool cut)
    {
        if (IsOperationActive)
        {
            SetStatusFlash("Ein anderer Vorgang läuft noch.");
            return;
        }
        if (_selectedItems.Count == 0) return;
        var paths = _selectedItems.Select(i => i.FullPath).ToList();
        if (cut)
        {
            var blocked = paths.Where(PathSafety.IsProtected).ToList();
            if (blocked.Count > 0)
            {
                _ = _dialogs.ShowMessageAsync("Geschützter Systemordner", "Geschützte Systemordner können nicht ausgeschnitten oder verschoben werden.", true);
                return;
            }
        }
        if (ClipboardService.TrySetFiles(paths, cut, out var error))
        {
            SetStatusFlash(cut ? $"{paths.Count} Element(e) ausgeschnitten." : $"{paths.Count} Element(e) kopiert.");
        }
        else
        {
            _ = _dialogs.ShowMessageAsync("Zwischenablage", error, true);
        }
    }

    private async Task PasteAsync()
    {
        if (IsOperationActive)
        {
            SetStatusFlash("Ein anderer Vorgang läuft noch.");
            return;
        }
        var target = ActiveTab.CurrentPath;
        if (SpecialPaths.IsPseudoPath(target) || !Directory.Exists(target))
        {
            SetStatusFlash("Einfügen ist nur in einem geöffneten Ordner möglich.");
            return;
        }
        var (paths, cut) = ClipboardService.GetFiles();
        if (paths.Count == 0)
        {
            SetStatusFlash("Die Zwischenablage enthält keine Dateien oder Ordner.");
            return;
        }
        await ExecuteCopyMoveAsync(paths, target, cut);
    }

    /// <summary>Wird von Drag-and-drop aufgerufen (aus der Dateiliste oder von außen).</summary>
    public async Task HandleDropAsync(IReadOnlyList<string> paths, string targetFolder, bool move)
    {
        if (IsOperationActive)
        {
            SetStatusFlash("Ein anderer Vorgang läuft noch.");
            return;
        }
        var target = targetFolder;
        if (string.IsNullOrWhiteSpace(target) || SpecialPaths.IsPseudoPath(target) || !Directory.Exists(target))
        {
            SetStatusFlash("Elemente können nur in einen Ordner gezogen werden.");
            return;
        }
        var existing = paths.Where(p => File.Exists(p) || Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (existing.Count == 0) return;
        await ExecuteCopyMoveAsync(existing, target, move);
    }

    private async Task ExecuteCopyMoveAsync(IReadOnlyList<string> sources, string targetDirectory, bool move)
    {
        var title = move ? "Elemente werden verschoben" : "Elemente werden kopiert";
        BeginOperation(title);
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        _dialogs.ResetConflictSession();
        try
        {
            var progress = new Progress<OperationProgress>(UpdateOperationProgress);
            var result = await _operations.CopyOrMoveAsync(sources, targetDirectory, move, ResolveConflictFromBackground, progress, cts.Token);
            CompleteOperation();

            var parts = new List<string>();
            if (result.Copied > 0) parts.Add($"{result.Copied} kopiert");
            if (result.Moved > 0) parts.Add($"{result.Moved} verschoben");
            if (result.Skipped > 0) parts.Add($"{result.Skipped} übersprungen");
            if (result.Cancelled) parts.Add("abgebrochen");
            SetStatusFlash(parts.Count > 0 ? string.Join(" · ", parts) : (result.Cancelled ? "Vorgang abgebrochen." : "Keine Änderungen vorgenommen."));

            await ReloadActiveAsync();
            if (result.Errors.Count > 0)
            {
                var text = string.Join(Environment.NewLine, result.Errors.Take(12));
                if (result.Errors.Count > 12) text += Environment.NewLine + $"… und {result.Errors.Count - 12} weitere Fehler.";
                await _dialogs.ShowMessageAsync("Einige Elemente konnten nicht verarbeitet werden", text, true);
            }
        }
        catch (OperationCanceledException)
        {
            CompleteOperation();
            SetStatusFlash("Vorgang abgebrochen.");
            await ReloadActiveAsync();
        }
        catch (FileOperationException ex)
        {
            CompleteOperation();
            await _dialogs.ShowMessageAsync("Vorgang fehlgeschlagen", ex.Message, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException)
        {
            CompleteOperation();
            await _dialogs.ShowMessageAsync("Vorgang fehlgeschlagen", ex.Message, true);
        }
    }

    private ConflictAction ResolveConflictFromBackground(string source, string target)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return _dialogs.ResolveConflictAsync(source, target).GetAwaiter().GetResult();
        }
        return dispatcher.Invoke(() => _dialogs.ResolveConflictAsync(source, target).GetAwaiter().GetResult());
    }

    private void BeginOperation(string title)
    {
        IsOperationActive = true;
        OperationTitle = title;
        OperationCurrentItem = string.Empty;
        OperationPercent = 0;
        OperationCanCancel = true;
        _statusOverride = string.Empty;
        OnPropertyChanged(nameof(StatusText));
    }

    private void UpdateOperationProgress(OperationProgress progress)
    {
        OperationTitle = progress.Status;
        OperationCurrentItem = progress.CurrentItem;
        OperationPercent = Math.Clamp(progress.Percent, 0, 100);
    }

    private void CompleteOperation()
    {
        if (_operationCts is not null)
        {
            _operationCts = null;
        }
        OperationCanCancel = false;
        OperationPercent = 100;
        IsOperationActive = false;
        CommandManager.InvalidateRequerySuggested();
    }

    private void CancelOperation()
    {
        if (!IsOperationActive) return;
        OperationCanCancel = false;
        OperationTitle = "Vorgang wird abgebrochen…";
        _operationCts?.Cancel();
    }

    public void RequestCancelForClose()
    {
        if (IsOperationActive) CancelOperation();
    }

    // ---------------------------------------------------------------------
    // Erstellen, Umbenennen, Löschen
    // ---------------------------------------------------------------------

    private bool EnsureCreateLocation()
    {
        if (IsOperationActive)
        {
            SetStatusFlash("Während eines laufenden Vorgangs können keine neuen Elemente erstellt werden.");
            return false;
        }
        if (ActiveTab.IsThisPc || ActiveTab.IsNetworkView || SpecialPaths.IsPseudoPath(ActiveTab.CurrentPath) || !Directory.Exists(ActiveTab.CurrentPath))
        {
            SetStatusFlash("Wechseln Sie zuerst in einen Ordner, um neue Elemente zu erstellen.");
            return false;
        }
        if (PathSafety.IsProtected(ActiveTab.CurrentPath))
        {
            _ = _dialogs.ShowMessageAsync("Geschützter Systemordner", "In geschützten Systemordnern können keine neuen Elemente erstellt werden.", true);
            return false;
        }
        return true;
    }

    private async Task NewFolderAsync()
    {
        if (!EnsureCreateLocation()) return;
        var parent = ActiveTab.CurrentPath;
        var initial = FileSystemService.GetUniqueName(parent, "Neuer Ordner", string.Empty, isFolder: true);
        var name = await _dialogs.PromptTextAsync("Neuer Ordner", "Name des neuen Ordners:", initial, "Erstellen", n => ValidateNewName(parent, n));
        if (name is null) return;
        try
        {
            var path = await _fileSystem.CreateDirectoryAsync(parent, name);
            SetStatusFlash($"Ordner „{name}“ erstellt.");
            await ReloadActiveAsync(path);
        }
        catch (FileOperationException ex)
        {
            await _dialogs.ShowMessageAsync("Ordner konnte nicht erstellt werden", ex.Message, true);
        }
    }

    private async Task NewFileAsync(bool isTextDocument)
    {
        if (!EnsureCreateLocation()) return;
        var parent = ActiveTab.CurrentPath;
        if (isTextDocument)
        {
            var initialText = FileSystemService.GetUniqueName(parent, "Neues Textdokument", ".txt", isFolder: false);
            var textName = await _dialogs.PromptTextAsync("Neues Textdokument", "Name der neuen Textdatei:", initialText, "Erstellen", n => ValidateNewName(parent, n));
            if (textName is null) return;
            try
            {
                var path = await _fileSystem.CreateFileAsync(parent, textName);
                SetStatusFlash($"Datei „{textName}“ erstellt.");
                await ReloadActiveAsync(path);
            }
            catch (FileOperationException ex)
            {
                await _dialogs.ShowMessageAsync("Datei konnte nicht erstellt werden", ex.Message, true);
            }
            return;
        }

        var initial = FileSystemService.GetUniqueName(parent, "Neue Datei", ".txt", isFolder: false);
        var name = await _dialogs.PromptTextAsync("Neue Datei", "Name der neuen Datei (mit Endung, z. B. Notizen.md):", initial, "Erstellen", n => ValidateNewName(parent, n));
        if (name is null) return;
        try
        {
            var path = await _fileSystem.CreateFileAsync(parent, name);
            SetStatusFlash($"Datei „{name}“ erstellt.");
            await ReloadActiveAsync(path);
        }
        catch (FileOperationException ex)
        {
            await _dialogs.ShowMessageAsync("Datei konnte nicht erstellt werden", ex.Message, true);
        }
    }

    private static string? ValidateNewName(string parent, string? name)
    {
        try
        {
            var valid = FileSystemService.ValidateName(name);
            if (FileSystemService.Exists(Path.Combine(parent, valid))) return $"„{valid}“ existiert bereits in diesem Ordner.";
            return null;
        }
        catch (FileOperationException ex)
        {
            return ex.Message;
        }
    }

    private async Task RenameSelectedAsync()
    {
        if (IsOperationActive)
        {
            SetStatusFlash("Ein anderer Vorgang läuft noch.");
            return;
        }
        var item = SelectedItem;
        if (item is null)
        {
            SetStatusFlash("Wählen Sie genau ein Element zum Umbenennen aus.");
            return;
        }
        if (item.IsDrive)
        {
            SetStatusFlash("Laufwerke können nicht umbenannt werden.");
            return;
        }
        if (PathSafety.IsProtected(item.FullPath))
        {
            await _dialogs.ShowMessageAsync("Geschützter Systemordner", $"„{item.Name}“ ist ein geschütztes Systemelement und kann nicht umbenannt werden.", true);
            return;
        }

        var parent = Path.GetDirectoryName(item.FullPath) ?? string.Empty;
        var newName = await _dialogs.PromptTextAsync("Umbenennen", $"Neuer Name für „{item.Name}“:", item.Name, "Umbenennen", n =>
        {
            try
            {
                var valid = FileSystemService.ValidateName(n);
                if (string.Equals(valid, item.Name, StringComparison.Ordinal)) return null;
                if (FileSystemService.Exists(Path.Combine(parent, valid))) return $"„{valid}“ existiert bereits in diesem Ordner.";
                return null;
            }
            catch (FileOperationException ex)
            {
                return ex.Message;
            }
        });
        if (newName is null || string.Equals(newName, item.Name, StringComparison.Ordinal)) return;

        try
        {
            var oldPath = item.FullPath;
            var newPath = await _fileSystem.RenameAsync(oldPath, newName);
            UpdateSettingsAfterRename(oldPath, newPath);
            SetStatusFlash($"Umbenannt in „{newName}“.");
            await ReloadActiveAsync(newPath);
        }
        catch (FileOperationException ex)
        {
            await _dialogs.ShowMessageAsync("Umbenennen nicht möglich", ex.Message, true);
        }
    }

    private void UpdateSettingsAfterRename(string oldPath, string newPath)
    {
        if (Settings.FolderColors.TryGetValue(oldPath, out var color))
        {
            Settings.FolderColors.Remove(oldPath);
            Settings.FolderColors[newPath] = color;
        }
        if (Settings.FolderUsage.TryGetValue(oldPath, out var usage))
        {
            Settings.FolderUsage.Remove(oldPath);
            Settings.FolderUsage[newPath] = usage;
        }
        var favIndex = Settings.Favorites.FindIndex(f => string.Equals(f, oldPath, StringComparison.OrdinalIgnoreCase));
        if (favIndex >= 0) Settings.Favorites[favIndex] = newPath;
        if (string.Equals(Settings.LastFolder, oldPath, StringComparison.OrdinalIgnoreCase)) Settings.LastFolder = newPath;
        ScheduleSettingsSave();
        RebuildSidebar();
    }

    private async Task DeleteSelectedAsync(bool permanent)
    {
        if (IsOperationActive)
        {
            SetStatusFlash("Ein anderer Vorgang läuft noch.");
            return;
        }
        if (_selectedItems.Count == 0) return;
        var targets = _selectedItems.Select(i => i.FullPath).ToList();
        var protectedOnes = targets.Where(PathSafety.IsProtected).Select(p => SpecialPaths.GetDisplayName(p)).ToList();
        if (protectedOnes.Count > 0)
        {
            await _dialogs.ShowMessageAsync("Geschützter Systemordner",
                "Diese Elemente sind kritische Systemordner oder Laufwerke und können nicht gelöscht werden:" + Environment.NewLine + string.Join(Environment.NewLine, protectedOnes.Select(n => "• " + n)), true);
            return;
        }

        if (Settings.ConfirmDelete)
        {
            var preview = string.Join(Environment.NewLine, targets.Take(6).Select(p => "• " + Path.GetFileName(p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))));
            if (targets.Count > 6) preview += Environment.NewLine + $"… und {targets.Count - 6} weitere";
            var countText = FileFormatting.FormatCount(targets.Count);
            var verb = targets.Count == 1 ? "wird" : "werden";
            var message = permanent
                ? $"{countText} {verb} endgültig gelöscht und kann nicht wiederhergestellt werden:{Environment.NewLine}{Environment.NewLine}{preview}"
                : $"{countText} {verb} in den Papierkorb verschoben:{Environment.NewLine}{Environment.NewLine}{preview}";
            var confirmed = await _dialogs.ConfirmAsync(
                permanent ? "Endgültig löschen" : "In den Papierkorb verschieben",
                message,
                permanent ? "Endgültig löschen" : "In Papierkorb",
                "Abbrechen",
                permanent);
            if (!confirmed) return;
        }

        BeginOperation(permanent ? "Elemente werden endgültig gelöscht" : "Elemente werden in den Papierkorb verschoben");
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        OperationResult? result = null;
        try
        {
            var progress = new Progress<OperationProgress>(UpdateOperationProgress);
            result = await _fileSystem.DeleteAsync(targets, permanent, progress, cts.Token);
            CompleteOperation();
            var parts = new List<string>();
            if (result.Deleted > 0) parts.Add(permanent ? $"{result.Deleted} endgültig gelöscht" : $"{result.Deleted} in den Papierkorb verschoben");
            if (result.Errors.Count > 0) parts.Add($"{result.Errors.Count} fehlgeschlagen");
            SetStatusFlash(parts.Count > 0 ? string.Join(" · ", parts) : "Keine Elemente gelöscht.");
        }
        catch (OperationCanceledException)
        {
            CompleteOperation();
            SetStatusFlash("Vorgang abgebrochen.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FileOperationException or System.Security.SecurityException)
        {
            CompleteOperation();
            await _dialogs.ShowMessageAsync("Löschen nicht möglich", ex.Message, true);
        }

        await ReloadActiveAsync();
        if (result is not null && result.Errors.Count > 0)
        {
            var text = string.Join(Environment.NewLine, result.Errors.Take(12));
            if (result.Errors.Count > 12) text += Environment.NewLine + $"… und {result.Errors.Count - 12} weitere Fehler.";
            await _dialogs.ShowMessageAsync("Einige Elemente konnten nicht gelöscht werden", text, true);
        }
    }

    private async Task ReloadActiveAsync(string? selectPath = null)
    {
        if (ActiveTab.IsSearchMode && ActiveTab.CanSearch && !string.IsNullOrWhiteSpace(ActiveTab.SearchText))
        {
            await StartSearchAsync(ActiveTab, ActiveTab.SearchText, ActiveTab.SearchKind, ActiveTab.SearchDate, ActiveTab.SearchSize);
        }
        else
        {
            await NavigateAsync(ActiveTab.CurrentPath, ActiveTab, addHistory: false, trackUsage: false);
        }
        if (!string.IsNullOrWhiteSpace(selectPath)) SelectItemRequested?.Invoke(selectPath);
    }

    // ---------------------------------------------------------------------
    // Favoriten, Ordnerfarben, Seitenleiste
    // ---------------------------------------------------------------------

    private void ToggleFavoriteOfSelection()
    {
        var folder = _selectedItems.FirstOrDefault(i => i.IsFolder && !i.IsDrive);
        ToggleFavorite(folder?.FullPath ?? ActiveTab.CurrentPath);
    }

    private void ToggleFavorite(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath) || SpecialPaths.IsPseudoPath(rawPath) || SpecialPaths.IsRecycleBin(rawPath))
        {
            SetStatusFlash("Nur echte Ordner können als Favorit gespeichert werden.");
            return;
        }
        string path;
        try { path = SpecialPaths.NormalizeDirectoryPath(rawPath); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return; }
        if (!Directory.Exists(path))
        {
            SetStatusFlash("Der Ordner wurde nicht gefunden.");
            return;
        }

        var existing = Settings.Favorites.FindIndex(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0)
        {
            Settings.Favorites.RemoveAt(existing);
            SetStatusFlash($"„{SpecialPaths.GetDisplayName(path)}“ aus Favoriten entfernt.");
        }
        else
        {
            Settings.Favorites.Insert(0, path);
            SetStatusFlash($"„{SpecialPaths.GetDisplayName(path)}“ zu Favoriten hinzugefügt.");
        }
        ScheduleSettingsSave();
        RebuildSidebar();
    }

    private bool IsFavorite(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || SpecialPaths.IsPseudoPath(path)) return false;
        return Settings.Favorites.Any(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
    }

    private void TrackFolderUsage(string path)
    {
        if (SpecialPaths.IsPseudoPath(path)) return;
        Settings.FolderUsage.TryGetValue(path, out var count);
        Settings.FolderUsage[path] = count + 1;
        if (Settings.FolderUsage.Count > 250)
        {
            foreach (var key in Settings.FolderUsage.OrderBy(p => p.Value).Take(Settings.FolderUsage.Count - 200).Select(p => p.Key).ToList())
            {
                Settings.FolderUsage.Remove(key);
            }
        }
    }

    private async Task ChooseFolderColorAsync()
    {
        var folders = _selectedItems.Where(i => i.IsFolder && !i.IsDrive).ToList();
        if (folders.Count == 0)
        {
            SetStatusFlash("Wählen Sie einen Ordner aus, um seine Farbe zu ändern.");
            return;
        }
        string? current = null;
        if (folders.Count == 1) Settings.FolderColors.TryGetValue(SpecialPaths.NormalizeDirectoryPath(folders[0].FullPath), out current);
        var result = await _dialogs.PickFolderColorAsync(current, folders.Count);
        if (result is null) return;
        foreach (var folder in folders)
        {
            var key = SpecialPaths.NormalizeDirectoryPath(folder.FullPath);
            if (result.Length == 0) Settings.FolderColors.Remove(key);
            else Settings.FolderColors[key] = result;
        }
        ScheduleSettingsSave();
        ApplyFolderColors(ActiveTab.Items);
        SetStatusFlash(result.Length == 0 ? "Ordnerfarbe zurückgesetzt." : "Ordnerfarbe geändert.");
    }

    private void ApplyFolderColors(IEnumerable<FileSystemItem> items)
    {
        foreach (var item in items)
        {
            if (!item.IsFolder || item.IsDrive) continue;
            Settings.FolderColors.TryGetValue(item.FullPath, out var hex);
            item.ApplyFolderColor(hex);
        }
    }

    private void RebuildSidebar()
    {
        Favorites.Clear();
        foreach (var fav in Settings.Favorites)
        {
            if (string.IsNullOrWhiteSpace(fav)) continue;
            Favorites.Add(new NavItemViewModel
            {
                Label = SpecialPaths.GetDisplayName(fav),
                Target = fav,
                Glyph = "\uE735",
                Tooltip = fav,
                IsFavorite = true
            });
        }

        Frequent.Clear();
        var quickTargets = QuickAccess.Select(q => q.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var favorites = Settings.Favorites.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Settings.FolderUsage
                     .Where(p => p.Value > 1 && Directory.Exists(p.Key) && !quickTargets.Contains(p.Key) && !favorites.Contains(p.Key))
                     .OrderByDescending(p => p.Value)
                     .ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                     .Take(4))
        {
            Frequent.Add(new NavItemViewModel
            {
                Label = SpecialPaths.GetDisplayName(entry.Key),
                Target = entry.Key,
                Glyph = "\uE81C",
                Tooltip = $"{entry.Key} · {entry.Value}× geöffnet"
            });
        }

        IsCurrentFavorite = IsFavorite(ActiveTab.CurrentPath);
        UpdateSidebarActive();
    }

    private void RebuildDrivesSidebar()
    {
        Drives.Clear();
        Drives.Add(new NavItemViewModel { Label = "Dieser PC", Target = SpecialPaths.ThisPc, Glyph = "\uE7F4", Tooltip = "Dieser PC" });
        foreach (var drive in _allDrives)
        {
            Drives.Add(new NavItemViewModel { Label = drive.DisplayName, Target = drive.FullPath, Glyph = drive.Glyph, Tooltip = drive.FullPath });
        }

        NetworkItems.Clear();
        NetworkItems.Add(new NavItemViewModel { Label = "Netzwerk", Target = SpecialPaths.Network, Glyph = "\uE968", Tooltip = "Netzwerkumgebung" });
        foreach (var drive in _networkDrives)
        {
            NetworkItems.Add(new NavItemViewModel { Label = drive.DisplayName, Target = drive.FullPath, Glyph = drive.Glyph, Tooltip = drive.FullPath });
        }

        UpdateSidebarActive();
    }

    private void UpdateSidebarActive()
    {
        var current = ActiveTab.CurrentPath;
        foreach (var item in Favorites) item.IsActive = string.Equals(item.Target, current, StringComparison.OrdinalIgnoreCase);
        foreach (var item in Frequent) item.IsActive = string.Equals(item.Target, current, StringComparison.OrdinalIgnoreCase);
        foreach (var item in QuickAccess) item.IsActive = string.Equals(item.Target, current, StringComparison.OrdinalIgnoreCase);
        foreach (var item in Drives) item.IsActive = string.Equals(item.Target, current, StringComparison.OrdinalIgnoreCase);
        foreach (var item in NetworkItems) item.IsActive = string.Equals(item.Target, current, StringComparison.OrdinalIgnoreCase);
    }

    private async Task ConnectNetworkAsync()
    {
        var input = await _dialogs.PromptTextAsync("Netzwerkadresse öffnen", "Geben Sie eine Netzwerkfreigabe ein (z. B. \\\\server\\freigabe):", "\\\\", "Öffnen", text =>
        {
            var value = (text ?? string.Empty).Trim();
            if (!value.StartsWith(@"\\", StringComparison.Ordinal) || value.Length < 5) return "Bitte geben Sie einen UNC-Pfad ein, der mit \\\\ beginnt.";
            return null;
        });
        if (input is null) return;
        await NavigateAsync(input);
    }

    // ---------------------------------------------------------------------
    // Einstellungen, Updates und Speichern
    // ---------------------------------------------------------------------

    private async Task OpenSettingsAsync()
    {
        await _dialogs.ShowSettingsAsync(Settings, OnSettingsChanged);
        _settingsService.Save(Settings);
    }

    private async Task OpenUpdatesAsync()
    {
        await _dialogs.ShowUpdateAsync();
    }

    private void OnSettingsChanged()
    {
        ThemeManager.Apply(Settings.Theme, Settings.Accent);
        IsPreviewPaneVisible = Settings.ShowPreviewPane;
        ScheduleSettingsSave();
        _ = UpdatePreviewAsync();

        if (_appliedShowHidden != Settings.ShowHidden || _appliedShowExtensions != Settings.ShowExtensions)
        {
            _appliedShowHidden = Settings.ShowHidden;
            _appliedShowExtensions = Settings.ShowExtensions;
            _ = ReloadForSettingsAsync();
        }
    }

    private async Task ReloadForSettingsAsync()
    {
        if (IsOperationActive) return;
        if (ActiveTab.IsSearchMode && ActiveTab.CanSearch && !string.IsNullOrWhiteSpace(ActiveTab.SearchText))
        {
            await StartSearchAsync(ActiveTab, ActiveTab.SearchText, ActiveTab.SearchKind, ActiveTab.SearchDate, ActiveTab.SearchSize);
        }
        else if (!ActiveTab.IsThisPc && !ActiveTab.IsNetworkView)
        {
            await NavigateAsync(ActiveTab.CurrentPath, ActiveTab, addHistory: false, trackUsage: false);
        }
    }

    private void ScheduleSettingsSave()
    {
        _settingsSaveCts?.Cancel();
        var cts = new CancellationTokenSource();
        _settingsSaveCts = cts;
        _ = SaveSettingsDelayedAsync(cts);
    }

    private async Task SaveSettingsDelayedAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(700, cts.Token);
            if (!cts.IsCancellationRequested) _settingsService.Save(Settings);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine("Einstellungen konnten nicht gespeichert werden: " + ex.Message);
        }
    }

    public void FlushSettings()
    {
        _settingsSaveCts?.Cancel();
        _settingsService.Save(Settings);
    }
}
