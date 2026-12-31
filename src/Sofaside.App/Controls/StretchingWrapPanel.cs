using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Sofaside.App.Controls;

/// <summary>
/// Lays items out in rows, stretching each a little so every row reaches the edge. Only the rows near the visible
/// part of the page exist, so a library of thousands opens as quickly as a small one. Every row has the height of
/// the first item, which always exists.
/// </summary>
internal sealed class StretchingWrapPanel : VirtualizingPanel
{
    public static readonly DependencyProperty ItemWidthProperty = DependencyProperty.Register(
        nameof(ItemWidth),
        typeof(double),
        typeof(StretchingWrapPanel),
        new FrameworkPropertyMetadata(158d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private const double GapX = 18;

    /// <summary>How far beyond the visible part rows are made, in screens. The next press finds them there.</summary>
    private const double Ahead = 0.6;

    private SmoothScrollViewer? _page;
    private int _columns = 1;
    private double _width;
    private double _rowHeight;
    private (int First, int Last) _rows = (0, 0);

    public StretchingWrapPanel()
    {
        Loaded += (_, _) =>
        {
            _page = FindPage();
            LayoutUpdated += OnLayoutUpdated;
        };
        Unloaded += (_, _) => LayoutUpdated -= OnLayoutUpdated;
    }

    /// <summary>The smallest width an item gets. Infinity makes it a list with one item in each row.</summary>
    public double ItemWidth
    {
        get => (double)GetValue(ItemWidthProperty);
        set => SetValue(ItemWidthProperty, value);
    }

    public double GapY { get; set; } = 22;

    protected override Size MeasureOverride(Size availableSize)
    {
        // The generator only exists once the children were asked for.
        var children = InternalChildren;
        var count = ItemsControl.GetItemsOwner(this)?.Items.Count ?? 0;
        (_columns, _width) = Fit(availableSize.Width);
        var (first, last) = (_rows.First * _columns, Math.Min(((_rows.Last + 1) * _columns) - 1, count - 1));
        RemoveOutside(first, last);
        if (count == 0)
        {
            return new Size(availableSize.Width, 0);
        }

        Create(0, 0);
        Create(Math.Max(1, first), last);
        foreach (UIElement child in children)
        {
            child.Measure(new Size(_width, double.PositiveInfinity));
        }

        _rowHeight = children[0].DesiredSize.Height + GapY;
        return new Size(availableSize.Width, Math.Ceiling(count / (double)_columns) * _rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            InternalChildren[i].Arrange(PlaceOf(IndexOf(i)));
        }

        return finalSize;
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        var position = args.Action == NotifyCollectionChangedAction.Move ? args.OldPosition : args.Position;
        if (args.Action is NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace
            or NotifyCollectionChangedAction.Move && args.ItemUICount > 0)
        {
            RemoveInternalChildRange(position.Index, args.ItemUICount);
        }

        base.OnItemsChanged(sender, args);
    }

    /// <summary>Scrolls to an item, also to one that doesn't exist yet.</summary>
    protected override void BringIndexIntoView(int index) => BringIntoView(PlaceOf(index));

    private Rect PlaceOf(int index) => new(
        index % _columns * (_width + GapX),
        index / _columns * _rowHeight,
        _width,
        Math.Max(0, _rowHeight - GapY));

    private int IndexOf(int child) =>
        ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(child, 0));

    /// <summary>What has focus or is being dragged stays, wherever it is.</summary>
    private void RemoveOutside(int first, int last)
    {
        for (var i = InternalChildren.Count - 1; i >= 0; i--)
        {
            var index = IndexOf(i);
            var isNeeded = index == 0 || (index >= first && index <= last);
            var child = InternalChildren[i];
            if (!isNeeded && !child.IsKeyboardFocusWithin && GetIsContainerVirtualizable(child))
            {
                ((IRecyclingItemContainerGenerator)ItemContainerGenerator).Recycle(new GeneratorPosition(i, 0), 1);
                RemoveInternalChildRange(i, 1);
            }
        }
    }

    private void Create(int first, int last)
    {
        if (first > last)
        {
            return;
        }

        var start = ItemContainerGenerator.GeneratorPositionFromIndex(first);
        var place = start.Offset == 0 ? start.Index : start.Index + 1;
        using (ItemContainerGenerator.StartAt(start, GeneratorDirection.Forward, allowStartAtRealizedItem: true))
        {
            for (var index = first; index <= last; index++, place++)
            {
                var child = (UIElement)ItemContainerGenerator.GenerateNext(out _);
                if (place < InternalChildren.Count && InternalChildren[place] == child)
                {
                    continue;
                }

                InsertInternalChild(place, child);
                ItemContainerGenerator.PrepareItemContainer(child);
            }
        }
    }

    /// <summary>Runs after every layout, which includes every bit of scrolling.</summary>
    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        var rows = FindRows();
        if (rows != _rows)
        {
            _rows = rows;
            InvalidateMeasure();
        }
    }

    /// <summary>The rows that should exist now. The last comes before the first when there are none.</summary>
    private (int First, int Last) FindRows()
    {
        if (_page is null || _rowHeight <= 0 || !_page.IsAncestorOf(this))
        {
            return _rows;
        }

        var top = -TranslatePoint(default, _page).Y;
        var ahead = _page.ActualHeight * Ahead;
        var first = Math.Max(0, (int)Math.Floor((top - ahead) / _rowHeight));
        var last = (int)Math.Floor(
            Math.Min(top + _page.ActualHeight + ahead, ActualHeight - 1) / _rowHeight);
        return last < first ? (1, 0) : (first, last);
    }

    private SmoothScrollViewer? FindPage()
    {
        DependencyObject? parent = this;
        while (parent is not null and not SmoothScrollViewer { IsSideways: false })
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        return (SmoothScrollViewer?)parent;
    }

    private (int Columns, double Width) Fit(double available)
    {
        var columns = Math.Max(1, (int)((available + GapX) / (ItemWidth + GapX)));
        return (columns, Math.Floor((available + GapX) / columns) - GapX);
    }
}
