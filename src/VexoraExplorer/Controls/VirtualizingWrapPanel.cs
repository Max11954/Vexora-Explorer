using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace VexoraExplorer.Controls;

/// <summary>
/// Virtualisierendes Kachel-Panel für große Ordner. Es erzeugt nur die sichtbaren Elemente
/// und unterstützt pixelgenaues Scrollen über IScrollInfo.
/// </summary>
public sealed class VirtualizingWrapPanel : VirtualizingPanel, IScrollInfo
{
    public static readonly DependencyProperty ItemWidthProperty = DependencyProperty.Register(
        nameof(ItemWidth), typeof(double), typeof(VirtualizingWrapPanel),
        new FrameworkPropertyMetadata(116d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ItemHeightProperty = DependencyProperty.Register(
        nameof(ItemHeight), typeof(double), typeof(VirtualizingWrapPanel),
        new FrameworkPropertyMetadata(112d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty StretchItemsProperty = DependencyProperty.Register(
        nameof(StretchItems), typeof(bool), typeof(VirtualizingWrapPanel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private double _cellWidth = 116d;
    private Size _extent = new(0, 0);
    private Size _viewport = new(0, 0);
    private Point _offset;
    private int _itemsPerRow = 1;
    private int _firstVisibleIndex;
    private int _lastVisibleIndexExclusive;

    public double ItemWidth
    {
        get => (double)GetValue(ItemWidthProperty);
        set => SetValue(ItemWidthProperty, value);
    }

    public double ItemHeight
    {
        get => (double)GetValue(ItemHeightProperty);
        set => SetValue(ItemHeightProperty, value);
    }

    /// <summary>Einspaltige Darstellung (Liste/Details): jedes Element nimmt die volle Breite ein.</summary>
    public bool StretchItems
    {
        get => (bool)GetValue(StretchItemsProperty);
        set => SetValue(StretchItemsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = ItemsControl.GetItemsOwner(this);
        var itemCount = owner?.Items.Count ?? 0;

        var widthConstraint = double.IsInfinity(availableSize.Width) || availableSize.Width <= 0
            ? Math.Max(ItemWidth * 4, ScrollOwner?.ViewportWidth ?? 0)
            : availableSize.Width;
        if (widthConstraint <= 0) widthConstraint = ItemWidth;

        _itemsPerRow = StretchItems ? 1 : Math.Max(1, (int)Math.Floor(widthConstraint / ItemWidth));
        _cellWidth = StretchItems ? widthConstraint : ItemWidth;
        var rowCount = itemCount == 0 ? 0 : (int)Math.Ceiling(itemCount / (double)_itemsPerRow);
        var extentHeight = rowCount * ItemHeight;

        double viewportHeight;
        if (double.IsInfinity(availableSize.Height) || availableSize.Height <= 0)
        {
            viewportHeight = ScrollOwner?.ViewportHeight ?? 0;
            if (viewportHeight <= 0) viewportHeight = extentHeight;
        }
        else
        {
            viewportHeight = availableSize.Height;
        }

        UpdateScrollInfo(new Size(widthConstraint, extentHeight), new Size(widthConstraint, viewportHeight));
        if (itemCount == 0)
        {
            CleanupItems(0, 0);
            return new Size(widthConstraint, 0);
        }

        var firstRow = Math.Max(0, (int)Math.Floor(_offset.Y / ItemHeight));
        var visibleRowCount = Math.Max(1, (int)Math.Ceiling(_viewport.Height / ItemHeight) + 1);
        var startIndex = Math.Min(itemCount - 1, firstRow * _itemsPerRow);
        var endIndex = Math.Min(itemCount, startIndex + visibleRowCount * _itemsPerRow);
        if (endIndex <= startIndex) endIndex = Math.Min(itemCount, startIndex + _itemsPerRow);

        RealizeItems(startIndex, endIndex);
        CleanupItems(startIndex, endIndex);
        _firstVisibleIndex = startIndex;
        _lastVisibleIndexExclusive = endIndex;

        for (var i = 0; i < InternalChildren.Count; i++)
        {
            InternalChildren[i].Measure(new Size(_cellWidth, ItemHeight));
        }

        return new Size(widthConstraint, Math.Min(extentHeight, viewportHeight <= 0 ? extentHeight : viewportHeight));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var panelWidth = double.IsInfinity(finalSize.Width) || finalSize.Width <= 0 ? _viewport.Width : finalSize.Width;
        if (panelWidth <= 0) panelWidth = Math.Max(ItemWidth, _itemsPerRow * ItemWidth);
        var cellWidth = StretchItems ? panelWidth : ItemWidth;
        var horizontalInset = StretchItems ? 0 : Math.Max(0, (panelWidth - _itemsPerRow * ItemWidth) / 2);
        var baseY = -_offset.Y;

        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var itemIndex = _firstVisibleIndex + i;
            var row = itemIndex / _itemsPerRow;
            var column = itemIndex % _itemsPerRow;
            InternalChildren[i].Arrange(new Rect(horizontalInset + column * cellWidth, baseY + row * ItemHeight, cellWidth, ItemHeight));
        }

        return new Size(panelWidth, _viewport.Height > 0 ? _viewport.Height : finalSize.Height);
    }

    private void RealizeItems(int startIndex, int endIndex)
    {
        var generator = ItemContainerGenerator;
        if (generator is null) return;

        var startPosition = generator.GeneratorPositionFromIndex(startIndex);
        var childIndex = startPosition.Offset == 0 ? startPosition.Index : startPosition.Index + 1;
        using (generator.StartAt(startPosition, GeneratorDirection.Forward, true))
        {
            for (var itemIndex = startIndex; itemIndex < endIndex; itemIndex++, childIndex++)
            {
                var child = generator.GenerateNext(out var newlyRealized) as UIElement;
                if (child is null) continue;
                if (newlyRealized)
                {
                    if (childIndex >= InternalChildren.Count) AddInternalChild(child);
                    else InsertInternalChild(childIndex, child);
                    generator.PrepareItemContainer(child);
                }
                child.Measure(new Size(_cellWidth, ItemHeight));
            }
        }
    }

    private void CleanupItems(int minDesiredIndex, int maxDesiredIndexExclusive)
    {
        var children = InternalChildren;
        var generator = ItemContainerGenerator;
        if (generator is null || children.Count == 0) return;

        for (var i = children.Count - 1; i >= 0; i--)
        {
            var position = new GeneratorPosition(i, 0);
            var itemIndex = generator.IndexFromGeneratorPosition(position);
            if (itemIndex < minDesiredIndex || itemIndex >= maxDesiredIndexExclusive || itemIndex < 0)
            {
                generator.Remove(position, 1);
                RemoveInternalChildRange(i, 1);
            }
        }
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        switch (args.Action)
        {
            case NotifyCollectionChangedAction.Remove:
            case NotifyCollectionChangedAction.Replace:
                if (args.ItemUICount > 0) RemoveInternalChildRange(args.Position.Index, args.ItemUICount);
                break;
            case NotifyCollectionChangedAction.Reset:
                if (InternalChildren.Count > 0) RemoveInternalChildRange(0, InternalChildren.Count);
                _offset.Y = 0;
                break;
        }
        InvalidateMeasure();
    }

    protected override void BringIndexIntoView(int index)
    {
        if (index < 0) return;
        var row = index / Math.Max(1, _itemsPerRow);
        var top = row * ItemHeight;
        var bottom = top + ItemHeight;
        if (top < _offset.Y) SetVerticalOffset(top);
        else if (bottom > _offset.Y + _viewport.Height) SetVerticalOffset(bottom - _viewport.Height);
    }

    private void UpdateScrollInfo(Size extent, Size viewport)
    {
        var changed = !AreClose(_extent, extent) || !AreClose(_viewport, viewport);
        _extent = extent;
        _viewport = viewport;
        var maxOffset = Math.Max(0, _extent.Height - _viewport.Height);
        if (_offset.Y > maxOffset)
        {
            _offset.Y = maxOffset;
            changed = true;
        }
        if (_offset.X != 0)
        {
            _offset.X = 0;
            changed = true;
        }
        if (changed) ScrollOwner?.InvalidateScrollInfo();
    }

    private static bool AreClose(Size a, Size b)
        => Math.Abs(a.Width - b.Width) < 0.5 && Math.Abs(a.Height - b.Height) < 0.5;

    // ------------------------- IScrollInfo -------------------------

    public bool CanVerticallyScroll { get; set; } = true;
    public bool CanHorizontallyScroll { get; set; }
    public double ExtentWidth => _extent.Width;
    public double ExtentHeight => _extent.Height;
    public double ViewportWidth => _viewport.Width;
    public double ViewportHeight => _viewport.Height;
    public double HorizontalOffset => _offset.X;
    public double VerticalOffset => _offset.Y;
    public ScrollViewer? ScrollOwner { get; set; }

    public void LineUp() => SetVerticalOffset(VerticalOffset - 48);
    public void LineDown() => SetVerticalOffset(VerticalOffset + 48);
    public void LineLeft() { }
    public void LineRight() { }
    public void PageUp() => SetVerticalOffset(VerticalOffset - Math.Max(ItemHeight, ViewportHeight - ItemHeight));
    public void PageDown() => SetVerticalOffset(VerticalOffset + Math.Max(ItemHeight, ViewportHeight - ItemHeight));
    public void PageLeft() { }
    public void PageRight() { }
    public void MouseWheelUp() => SetVerticalOffset(VerticalOffset - Math.Max(48, ItemHeight * 0.75));
    public void MouseWheelDown() => SetVerticalOffset(VerticalOffset + Math.Max(48, ItemHeight * 0.75));
    public void MouseWheelLeft() { }
    public void MouseWheelRight() { }

    public void SetHorizontalOffset(double offset)
    {
    }

    public void SetVerticalOffset(double offset)
    {
        var maxOffset = Math.Max(0, _extent.Height - _viewport.Height);
        offset = Math.Clamp(offset, 0, maxOffset);
        if (Math.Abs(offset - _offset.Y) < 0.01) return;
        _offset.Y = offset;
        InvalidateMeasure();
        ScrollOwner?.InvalidateScrollInfo();
    }

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        if (visual is DependencyObject dependencyObject)
        {
            for (var i = 0; i < InternalChildren.Count; i++)
            {
                if (!ReferenceEquals(InternalChildren[i], visual) && !InternalChildren[i].IsAncestorOf(dependencyObject)) continue;
                var itemIndex = _firstVisibleIndex + i;
                var top = (itemIndex / _itemsPerRow) * ItemHeight;
                var bottom = top + ItemHeight;
                if (top < _offset.Y) SetVerticalOffset(top);
                else if (bottom > _offset.Y + _viewport.Height) SetVerticalOffset(bottom - _viewport.Height);
                return new Rect(0, top, _cellWidth, ItemHeight);
            }
        }
        return rectangle;
    }
}
