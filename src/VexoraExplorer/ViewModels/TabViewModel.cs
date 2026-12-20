using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.ViewModels;

public sealed class BreadcrumbItem
{
    public string Label { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public bool IsLast { get; init; }
}

public sealed class TabViewModel : ObservableObject
{
    private string _title = "Neuer Tab";
    private string _currentPath = string.Empty;
    private string _searchText = string.Empty;
    private bool _isActive;
    private bool _isLoading;
    private bool _isSearching;
    private bool _isSearchMode;
    private string _emptyTitle = "Dieser Ordner ist leer";
    private string _emptyHint = "Erstellen Sie eine neue Datei oder ziehen Sie Elemente hierher.";
    private string _emptyGlyph = "\uE8B7";
    private ViewMode _viewMode;
    private SortField _sortField;
    private bool _sortDescending;
    private SearchKindFilter _searchKind;
    private SearchDateFilter _searchDate;
    private SearchSizeFilter _searchSize;
    private bool _searchLimitReached;

    public RangeObservableCollection<FileSystemItem> Items { get; } = [];

    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string CurrentPath { get => _currentPath; set { if (SetProperty(ref _currentPath, value)) { OnPropertyChanged(nameof(IsThisPc)); OnPropertyChanged(nameof(IsNetworkView)); OnPropertyChanged(nameof(CanSearch)); OnPropertyChanged(nameof(Breadcrumbs)); } } }
    public string SearchText { get => _searchText; set { if (SetProperty(ref _searchText, value)) OnPropertyChanged(nameof(CanSearch)); } }
    public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }
    public bool IsLoading
    {
        get => _isLoading;
        set { if (SetProperty(ref _isLoading, value)) { OnPropertyChanged(nameof(IsEmpty)); OnPropertyChanged(nameof(ShowLoadingBar)); OnPropertyChanged(nameof(IsInitialLoading)); } }
    }
    public bool IsSearching
    {
        get => _isSearching;
        set { if (SetProperty(ref _isSearching, value)) { OnPropertyChanged(nameof(IsEmpty)); OnPropertyChanged(nameof(ShowLoadingBar)); OnPropertyChanged(nameof(IsInitialLoading)); OnPropertyChanged(nameof(LoadingText)); } }
    }
    public bool IsSearchMode
    {
        get => _isSearchMode;
        set { if (SetProperty(ref _isSearchMode, value)) { OnPropertyChanged(nameof(IsSearchActive)); OnPropertyChanged(nameof(IsEmpty)); } }
    }
    public bool IsSearchActive => _isSearchMode;
    public string EmptyTitle { get => _emptyTitle; set => SetProperty(ref _emptyTitle, value); }
    public string EmptyHint { get => _emptyHint; set => SetProperty(ref _emptyHint, value); }
    public string EmptyGlyph { get => _emptyGlyph; set => SetProperty(ref _emptyGlyph, value); }
    public bool IsThisPc => CurrentPath.Equals(SpecialPaths.ThisPc, StringComparison.OrdinalIgnoreCase);
    public bool IsNetworkView => CurrentPath.Equals(SpecialPaths.Network, StringComparison.OrdinalIgnoreCase);
    public bool CanSearch => !IsThisPc && !IsNetworkView;
    public bool ShowLoadingBar => IsLoading || IsSearching;
    public bool IsInitialLoading => Items.Count == 0 && (IsLoading || IsSearching);
    public string LoadingText => IsSearching ? "Suche läuft…" : "Wird geladen…";
    public bool IsEmpty => Items.Count == 0 && !IsLoading && !IsSearching;
    public SearchKindFilter SearchKind { get => _searchKind; set => SetProperty(ref _searchKind, value); }
    public SearchDateFilter SearchDate { get => _searchDate; set => SetProperty(ref _searchDate, value); }
    public SearchSizeFilter SearchSize { get => _searchSize; set => SetProperty(ref _searchSize, value); }
    public bool SearchLimitReached { get => _searchLimitReached; set => SetProperty(ref _searchLimitReached, value); }

    public ViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            if (SetProperty(ref _viewMode, value))
            {
                OnPropertyChanged(nameof(IsLargeView));
                OnPropertyChanged(nameof(IsSmallView));
                OnPropertyChanged(nameof(IsTileView));
                OnPropertyChanged(nameof(IsListView));
                OnPropertyChanged(nameof(IsDetailsView));
            }
        }
    }

    public bool IsLargeView => ViewMode == ViewMode.LargeIcons;
    public bool IsSmallView => ViewMode == ViewMode.SmallIcons;
    public bool IsTileView => ViewMode == ViewMode.Tiles;
    public bool IsListView => ViewMode == ViewMode.List;
    public bool IsDetailsView => ViewMode == ViewMode.Details;

    public SortField SortField
    {
        get => _sortField;
        set
        {
            if (SetProperty(ref _sortField, value))
            {
                OnPropertyChanged(nameof(IsSortName));
                OnPropertyChanged(nameof(IsSortSize));
                OnPropertyChanged(nameof(IsSortType));
                OnPropertyChanged(nameof(IsSortDate));
                OnPropertyChanged(nameof(SortSummary));
                OnPropertyChanged(nameof(SortArrowName));
                OnPropertyChanged(nameof(SortArrowSize));
                OnPropertyChanged(nameof(SortArrowType));
                OnPropertyChanged(nameof(SortArrowDate));
            }
        }
    }

    public bool SortDescending
    {
        get => _sortDescending;
        set
        {
            if (SetProperty(ref _sortDescending, value))
            {
                OnPropertyChanged(nameof(IsSortAscending));
                OnPropertyChanged(nameof(IsSortDescending));
                OnPropertyChanged(nameof(SortSummary));
                OnPropertyChanged(nameof(SortArrowName));
                OnPropertyChanged(nameof(SortArrowSize));
                OnPropertyChanged(nameof(SortArrowType));
                OnPropertyChanged(nameof(SortArrowDate));
            }
        }
    }

    public bool IsSortName => SortField == SortField.Name;
    public bool IsSortSize => SortField == SortField.Size;
    public bool IsSortType => SortField == SortField.Type;
    public bool IsSortDate => SortField == SortField.DateModified;
    public bool IsSortAscending => !SortDescending;
    public bool IsSortDescending => SortDescending;
    public string SortArrowName => SortField == SortField.Name ? (SortDescending ? " ↓" : " ↑") : string.Empty;
    public string SortArrowSize => SortField == SortField.Size ? (SortDescending ? " ↓" : " ↑") : string.Empty;
    public string SortArrowType => SortField == SortField.Type ? (SortDescending ? " ↓" : " ↑") : string.Empty;
    public string SortArrowDate => SortField == SortField.DateModified ? (SortDescending ? " ↓" : " ↑") : string.Empty;
    public string SortSummary => SortField switch
    {
        SortField.Size => "Größe" + (SortDescending ? " ↓" : " ↑"),
        SortField.Type => "Typ" + (SortDescending ? " ↓" : " ↑"),
        SortField.DateModified => "Datum" + (SortDescending ? " ↓" : " ↑"),
        _ => "Name" + (SortDescending ? " ↓" : " ↑")
    };

    public List<BreadcrumbItem> Breadcrumbs => BuildBreadcrumbs(CurrentPath);
    public List<string> BackStack { get; } = [];
    public List<string> ForwardStack { get; } = [];
    public int OperationVersion { get; set; }
    public bool SuppressSearchHandling { get; set; }

    public void RaiseItemsState()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsInitialLoading));
    }

    public void RaiseSearchState()
    {
        OnPropertyChanged(nameof(IsSearchActive));
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void RaiseHistoryState()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
    }

    public bool CanGoBack => BackStack.Count > 0;
    public bool CanGoForward => ForwardStack.Count > 0;

    public static List<BreadcrumbItem> BuildBreadcrumbs(string path)
    {
        var list = new List<BreadcrumbItem>();
        if (string.IsNullOrWhiteSpace(path)) return list;

        if (path.Equals(SpecialPaths.ThisPc, StringComparison.OrdinalIgnoreCase))
        {
            list.Add(new BreadcrumbItem { Label = "Dieser PC", Path = SpecialPaths.ThisPc, IsLast = true });
            return list;
        }
        if (path.Equals(SpecialPaths.Network, StringComparison.OrdinalIgnoreCase) || SpecialPaths.IsRecycleBin(path))
        {
            list.Add(new BreadcrumbItem { Label = SpecialPaths.GetDisplayName(path), Path = path, IsLast = true });
            return list;
        }

        list.Add(new BreadcrumbItem { Label = "Dieser PC", Path = SpecialPaths.ThisPc });
        try
        {
            var full = SpecialPaths.NormalizeDirectoryPath(path);
            var root = Path.GetPathRoot(full);
            if (string.IsNullOrWhiteSpace(root)) return list;
            var rootLabel = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (rootLabel.Length == 0) rootLabel = root;
            list.Add(new BreadcrumbItem { Label = rootLabel, Path = SpecialPaths.NormalizeDirectoryPath(root) });
            var remainder = full[root.Length..].Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (remainder.Length > 0)
            {
                var current = root;
                foreach (var segment in remainder.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
                {
                    current = Path.Combine(current, segment);
                    list.Add(new BreadcrumbItem { Label = segment, Path = SpecialPaths.NormalizeDirectoryPath(current) });
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return list;
        }

        if (list.Count > 0)
        {
            var last = list[^1];
            list[^1] = new BreadcrumbItem { Label = last.Label, Path = last.Path, IsLast = true };
        }
        return list;
    }
}

public sealed class NavItemViewModel : ObservableObject
{
    private bool _isActive;
    private bool _isFavorite;

    public string Label { get; init; } = string.Empty;
    public string Target { get; init; } = string.Empty;
    public string Glyph { get; init; } = string.Empty;
    public string Tooltip { get; init; } = string.Empty;

    public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }
    public bool IsFavorite { get => _isFavorite; set => SetProperty(ref _isFavorite, value); }
}
