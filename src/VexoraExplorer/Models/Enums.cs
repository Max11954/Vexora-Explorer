namespace VexoraExplorer.Models;

public enum ViewMode
{
    LargeIcons,
    SmallIcons,
    Tiles,
    List,
    Details
}

public enum SortField
{
    Name,
    Size,
    Type,
    DateModified
}

public enum SearchKindFilter
{
    All,
    Folders,
    Documents,
    Images,
    Videos,
    Music,
    Archives
}

public enum SearchDateFilter
{
    Any,
    Today,
    Last7Days,
    Last30Days
}

public enum SearchSizeFilter
{
    Any,
    SmallerThan1Mb,
    Between1And100Mb,
    LargerThan100Mb
}

public enum ThemeMode
{
    Dark,
    Light,
    System
}

public enum PreviewKind
{
    None,
    Info,
    Message,
    Text,
    Image
}

public enum ConflictAction
{
    Replace,
    Skip,
    KeepBoth
}

public sealed record OptionItem<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
