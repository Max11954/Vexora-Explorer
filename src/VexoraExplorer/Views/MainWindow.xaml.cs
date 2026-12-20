using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VexoraExplorer.Models;
using VexoraExplorer.Services;
using VexoraExplorer.ViewModels;

namespace VexoraExplorer.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly string? _initialPath;
    private Point? _dragStartPoint;
    private FileSystemItem? _dragItem;
    private ListBoxItem? _dragContainer;
    private bool _addressEditing;

    public MainWindow(MainViewModel vm, string? initialPath = null)
    {
        _vm = vm;
        _initialPath = initialPath;
        DataContext = vm;
        InitializeComponent();
        VersionBadgeText.Text = "v" + AppInfo.Version;
        FooterVersionText.Text = $"{AppInfo.ProductName} {AppInfo.Version}";

        ApplyInitialWindowBounds();
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        StateChanged += MainWindow_StateChanged;
        vm.CloseRequested += OnCloseRequested;
        vm.SelectItemRequested += SelectItemByPath;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;
        var argument = _initialPath ?? GetPathArgument();
        await _vm.InitializeAsync(argument);
        FilesList.Focus();
    }

    private static string? GetPathArgument()
    {
        foreach (var raw in Environment.GetCommandLineArgs().Skip(1))
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("--", StringComparison.Ordinal)) continue;
            return raw;
        }
        return null;
    }

    private void ApplyInitialWindowBounds()
    {
        var settings = _vm.Settings;
        Width = settings.WindowWidth;
        Height = settings.WindowHeight;
        if (double.IsFinite(settings.WindowLeft) && double.IsFinite(settings.WindowTop))
        {
            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualTop = SystemParameters.VirtualScreenTop;
            var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
            var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;
            if (settings.WindowLeft >= virtualLeft - 40 && settings.WindowTop >= virtualTop - 40 &&
                settings.WindowLeft + 300 <= virtualRight && settings.WindowTop + 200 <= virtualBottom)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = settings.WindowLeft;
                Top = settings.WindowTop;
            }
        }
        if (settings.WindowMaximized) WindowState = WindowState.Maximized;
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_vm.IsOperationActive)
        {
            e.Cancel = true;
            _vm.RequestCancelForClose();
            _vm.SetStatusFlash("Ein Dateivorgang läuft noch. Er wird abgebrochen – schließen Sie das Fenster danach erneut.");
            return;
        }

        var settings = _vm.Settings;
        settings.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            settings.WindowWidth = Width;
            settings.WindowHeight = Height;
            settings.WindowLeft = Left;
            settings.WindowTop = Top;
        }
        _vm.FlushSettings();
    }

    private void OnCloseRequested() => Close();

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (MaximizeButton is null || RootBorder is null) return;
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Wiederherstellen" : "Maximieren";
        RootBorder.BorderThickness = maximized ? new Thickness(0) : new Thickness(1);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    private void ToggleMaximize()
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // ------------------------------------------------------------------
    // Adressleiste
    // ------------------------------------------------------------------

    private void BeginAddressEdit()
    {
        if (_addressEditing) return;
        _addressEditing = true;
        BreadcrumbScroll.Visibility = Visibility.Collapsed;
        EditAddressButton.Visibility = Visibility.Collapsed;
        AddressBox.Text = _vm.ActiveTab.CurrentPath;
        AddressBox.Visibility = Visibility.Visible;
        AddressBox.Focus();
        AddressBox.SelectAll();
    }

    private void EndAddressEdit()
    {
        if (!_addressEditing) return;
        _addressEditing = false;
        AddressBox.Visibility = Visibility.Collapsed;
        BreadcrumbScroll.Visibility = Visibility.Visible;
        EditAddressButton.Visibility = Visibility.Visible;
    }

    private void AddressBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_addressEditing) return;
        if (FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null) return;
        BeginAddressEdit();
        e.Handled = true;
    }

    private void BeginAddressEdit_Click(object sender, RoutedEventArgs e)
    {
        BeginAddressEdit();
        e.Handled = true;
    }

    private async void AddressBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var text = AddressBox.Text;
            EndAddressEdit();
            e.Handled = true;
            await _vm.NavigateAsync(text);
            FilesList.Focus();
        }
        else if (e.Key == Key.Escape)
        {
            EndAddressEdit();
            e.Handled = true;
            FilesList.Focus();
        }
    }

    private void AddressBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_addressEditing) EndAddressEdit();
    }

    // ------------------------------------------------------------------
    // Suche und Filter
    // ------------------------------------------------------------------

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (!string.IsNullOrWhiteSpace(_vm.ActiveTab.SearchText)) _vm.RestartSearchCommand.Execute(null);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _vm.ClearSearchCommand.Execute(null);
            FilesList.Focus();
        }
    }

    private void SearchFilter_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (IsLoaded) _vm.NotifySearchSettingsChanged();
        }), DispatcherPriority.Background);
    }

    // ------------------------------------------------------------------
    // Befehlsleiste
    // ------------------------------------------------------------------

    private void NewButton_Click(object sender, RoutedEventArgs e)
    {
        if (NewButton.ContextMenu is null)
        {
            NewButton.ContextMenu = (ContextMenu)FindResource("NewMenu");
        }
        NewButton.ContextMenu.PlacementTarget = NewButton;
        NewButton.ContextMenu.Placement = PlacementMode.Bottom;
        NewButton.ContextMenu.IsOpen = true;
    }

    private void SortButton_Click(object sender, RoutedEventArgs e)
    {
        if (SortButton.ContextMenu is null || SortButton.ContextMenu.Items.Count == 0)
        {
            SortButton.ContextMenu = (ContextMenu)FindResource("SortMenu");
        }
        SortButton.ContextMenu.PlacementTarget = SortButton;
        SortButton.ContextMenu.Placement = PlacementMode.Bottom;
        SortButton.ContextMenu.IsOpen = true;
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        FilesList.Focus();
        FilesList.SelectAll();
    }

    // ------------------------------------------------------------------
    // Auswahl, Kontextmenü und Drag-and-drop
    // ------------------------------------------------------------------

    private void FilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _vm.UpdateSelection(FilesList.SelectedItems.Cast<FileSystemItem>().ToList());
    }

    private void FilesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(FilesList);
        _dragContainer = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        _dragItem = _dragContainer?.DataContext as FileSystemItem;
    }

    private void FilesList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragStartPoint is null || _dragItem is null) return;
        var position = e.GetPosition(FilesList);
        if (Math.Abs(position.X - _dragStartPoint.Value.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(position.Y - _dragStartPoint.Value.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        if (_dragContainer is not null && !_dragContainer.IsSelected)
        {
            FilesList.UnselectAll();
            _dragContainer.IsSelected = true;
        }
        FilesList.Focus();
        var paths = FilesList.SelectedItems.Cast<FileSystemItem>().Select(i => i.FullPath).Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
        _dragStartPoint = null;
        _dragItem = null;
        _dragContainer = null;
        if (paths.Length == 0) return;

        var data = new DataObject(DataFormats.FileDrop, paths);
        data.SetData("VexoraExplorer.Source", true);
        try
        {
            DragDrop.DoDragDrop(FilesList, data, DragDropEffects.Copy | DragDropEffects.Move);
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void FilesList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (container?.DataContext is FileSystemItem)
        {
            if (!container.IsSelected)
            {
                FilesList.UnselectAll();
                container.IsSelected = true;
            }
            FilesList.Focus();
        }
        else if (FilesList.SelectedItems.Count > 0)
        {
            // Rechtsklick auf den leeren Bereich: Das Hintergrundmenü bezieht sich auf den Ordner.
            FilesList.UnselectAll();
        }
    }

    private string? GetDropTargetFolder(object originalSource)
    {
        var container = FindAncestor<ListBoxItem>(originalSource as DependencyObject);
        if (container?.DataContext is FileSystemItem item && item.IsFolder) return item.FullPath;
        var current = _vm.ActiveTab.CurrentPath;
        return !SpecialPaths.IsPseudoPath(current) && Directory.Exists(current) ? current : null;
    }

    private static bool IsShiftDown => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

    private void FilesList_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) || GetDropTargetFolder(e.OriginalSource) is null)
        {
            e.Effects = DragDropEffects.None;
        }
        else
        {
            e.Effects = IsShiftDown ? DragDropEffects.Move : DragDropEffects.Copy;
        }
        e.Handled = true;
    }

    private void FilesList_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var target = GetDropTargetFolder(e.OriginalSource);
        if (target is null || e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        var move = IsShiftDown;
        _ = _vm.HandleDropAsync(paths, target, move);
    }

    private void Sidebar_DragOver(object sender, DragEventArgs e)
    {
        var target = GetSidebarDropTarget(e.OriginalSource);
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) || target is null)
        {
            e.Effects = DragDropEffects.None;
        }
        else
        {
            e.Effects = IsShiftDown ? DragDropEffects.Move : DragDropEffects.Copy;
        }
        e.Handled = true;
    }

    private void Sidebar_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var target = GetSidebarDropTarget(e.OriginalSource);
        if (target is null || e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        var move = IsShiftDown;
        _ = _vm.HandleDropAsync(paths, target, move);
    }

    private static string? GetSidebarDropTarget(object originalSource)
    {
        var button = FindAncestor<Button>(originalSource as DependencyObject);
        if (button?.DataContext is not NavItemViewModel nav) return null;
        if (SpecialPaths.IsPseudoPath(nav.Target) || !Directory.Exists(nav.Target)) return null;
        return nav.Target;
    }

    // ------------------------------------------------------------------
    // Auswahl nach Operationen
    // ------------------------------------------------------------------

    private void SelectItemByPath(string path)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var item = _vm.ActiveTab.Items.FirstOrDefault(i => string.Equals(i.FullPath, path, StringComparison.OrdinalIgnoreCase));
            if (item is null) return;
            FilesList.SelectedItems.Clear();
            FilesList.SelectedItems.Add(item);
            FilesList.ScrollIntoView(item);
            FilesList.Focus();
        }), DispatcherPriority.Background);
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        var current = source;
        while (current is not null)
        {
            if (current is T matched) return matched;
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return null;
    }

    // ------------------------------------------------------------------
    // Tastenkombinationen
    // ------------------------------------------------------------------

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled) return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        var ctrl = (modifiers & ModifierKeys.Control) != 0;
        var shift = (modifiers & ModifierKeys.Shift) != 0;
        var alt = (modifiers & ModifierKeys.Alt) != 0;
        var textFocus = Keyboard.FocusedElement is TextBoxBase or ComboBox or ComboBoxItem or PasswordBox;

        if (ctrl && key == Key.L)
        {
            BeginAddressEdit();
            e.Handled = true;
            return;
        }
        if (ctrl && key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }
        if (textFocus)
        {
            // Alle übrigen Tasten (auch Strg+C/X/V/A) gehören dem aktiven Textfeld.
            if (key == Key.F5) Execute(_vm.RefreshCommand);
            return;
        }
        if (ctrl && key == Key.T) { Execute(_vm.NewTabCommand); e.Handled = true; return; }
        if (ctrl && key == Key.W) { Execute(_vm.CloseTabCommand, _vm.ActiveTab); e.Handled = true; return; }
        if (ctrl && key == Key.N && shift) { Execute(_vm.NewFolderCommand); e.Handled = true; return; }
        if (ctrl && key == Key.N) { Execute(_vm.NewWindowCommand); e.Handled = true; return; }
        if (ctrl && key == Key.D) { Execute(_vm.ToggleFavoriteCommand); e.Handled = true; return; }
        if (ctrl && key == Key.Tab)
        {
            SwitchTab(shift ? -1 : 1);
            e.Handled = true;
            return;
        }
        if (ctrl && key == Key.A)
        {
            FilesList.Focus();
            FilesList.SelectAll();
            e.Handled = true;
            return;
        }
        if (ctrl && key == Key.C) { Execute(_vm.CopyCommand); e.Handled = true; return; }
        if (ctrl && key == Key.X) { Execute(_vm.CutCommand); e.Handled = true; return; }
        if (ctrl && key == Key.V) { Execute(_vm.PasteCommand); e.Handled = true; return; }

        if (alt && key == Key.Left) { Execute(_vm.BackCommand); e.Handled = true; return; }
        if (alt && key == Key.Right) { Execute(_vm.ForwardCommand); e.Handled = true; return; }
        if (alt && key == Key.Up) { Execute(_vm.UpCommand); e.Handled = true; return; }
        if (alt && key == Key.Enter) { Execute(_vm.OpenPropertiesCommand); e.Handled = true; return; }

        switch (key)
        {
            case Key.F5:
                Execute(_vm.RefreshCommand);
                e.Handled = true;
                break;
            case Key.F2:
                Execute(_vm.RenameCommand);
                e.Handled = true;
                break;
            case Key.F3:
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                break;
            case Key.Delete:
                if (FilesList.IsKeyboardFocusWithin || _vm.HasSelection)
                {
                    Execute(shift ? _vm.DeletePermanentlyCommand : _vm.DeleteCommand);
                    e.Handled = true;
                }
                break;
            case Key.Enter:
                if (FilesList.IsKeyboardFocusWithin && _vm.HasSelection)
                {
                    Execute(_vm.OpenItemCommand);
                    e.Handled = true;
                }
                break;
            case Key.Back:
                if (FilesList.IsKeyboardFocusWithin)
                {
                    Execute(_vm.UpCommand);
                    e.Handled = true;
                }
                break;
            case Key.Escape:
                if (_addressEditing)
                {
                    EndAddressEdit();
                    FilesList.Focus();
                    e.Handled = true;
                }
                else if (!string.IsNullOrEmpty(_vm.ActiveTab.SearchText))
                {
                    Execute(_vm.ClearSearchCommand);
                    FilesList.Focus();
                    e.Handled = true;
                }
                else if (FilesList.SelectedItems.Count > 0)
                {
                    FilesList.UnselectAll();
                    e.Handled = true;
                }
                break;
        }
    }

    private void SwitchTab(int delta)
    {
        var index = _vm.Tabs.IndexOf(_vm.ActiveTab);
        if (index < 0 || _vm.Tabs.Count < 2) return;
        var next = (index + delta + _vm.Tabs.Count) % _vm.Tabs.Count;
        _vm.ActivateTab(_vm.Tabs[next]);
        FilesList.Focus();
    }

    private static void Execute(ICommand command, object? parameter = null)
    {
        if (command.CanExecute(parameter)) command.Execute(parameter);
    }
}
