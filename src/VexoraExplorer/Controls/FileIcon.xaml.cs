using System.Windows;
using System.Windows.Controls;
using VexoraExplorer.Models;
using VexoraExplorer.Services;

namespace VexoraExplorer.Controls;

/// <summary>Zeigt ein Ordnersymbol in der gewählten Farbe oder ein asynchron geladenes Windows-Dateisymbol.</summary>
public partial class FileIcon : UserControl
{
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(
        nameof(Item), typeof(FileSystemItem), typeof(FileIcon), new PropertyMetadata(null, OnItemChanged));

    public static readonly DependencyProperty IconSizeProperty = DependencyProperty.Register(
        nameof(IconSize), typeof(double), typeof(FileIcon), new PropertyMetadata(32d, OnItemChanged));

    public static readonly DependencyProperty FolderFontSizeProperty = DependencyProperty.Register(
        nameof(FolderFontSize), typeof(double), typeof(FileIcon), new PropertyMetadata(32d));

    public static readonly DependencyProperty FallbackFontSizeProperty = DependencyProperty.Register(
        nameof(FallbackFontSize), typeof(double), typeof(FileIcon), new PropertyMetadata(24d));

    public FileIcon()
    {
        InitializeComponent();
        Loaded += (_, _) => LoadIcon();
    }

    public FileSystemItem? Item
    {
        get => (FileSystemItem?)GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public double FolderFontSize
    {
        get => (double)GetValue(FolderFontSizeProperty);
        set => SetValue(FolderFontSizeProperty, value);
    }

    public double FallbackFontSize
    {
        get => (double)GetValue(FallbackFontSizeProperty);
        set => SetValue(FallbackFontSizeProperty, value);
    }

    private static void OnItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FileIcon icon && icon.IsLoaded) icon.LoadIcon();
    }

    private async void LoadIcon()
    {
        var item = Item;
        if (item is null || item.IsFolder || item.Icon is not null) return;
        var large = IconSize >= 32;
        try
        {
            var image = await IconService.GetIconAsync(item.FullPath, large);
            if (ReferenceEquals(Item, item) && item.Icon is null) item.Icon = image;
        }
        catch (Exception ex) when (ex is OperationCanceledException or System.Runtime.InteropServices.COMException or IOException)
        {
        }
    }
}
