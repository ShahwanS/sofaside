using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Sofaside.App.Controls;

/// <summary>
/// Lets the user drag an item to a new place while the others make room. Works on any list whose items source is
/// <see cref="IReorderable"/>. Escape puts the item back.
/// </summary>
internal sealed class DragToReorder
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.RegisterAttached(
        "IsOn", typeof(bool), typeof(DragToReorder), new PropertyMetadata(false, OnIsOnChanged));

    private const double DistanceBeforeDragging = 8;
    private const double ScrollZone = 110;
    private const double FastestScroll = 22;

    private readonly ItemsControl _list;
    private readonly DispatcherTimer _scrollTimer;
    private Point? _pressedAt;
    private FrameworkElement? _item;
    private IReorderable? _items;
    private Window? _window;
    private SmoothScrollViewer? _page;
    private DragGhost? _ghost;
    private int _startIndex;
    private int _index;

    private DragToReorder(ItemsControl list)
    {
        _list = list;
        _scrollTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(16) };
        _scrollTimer.Tick += (_, _) => ScrollNearEdge();
        list.PreviewMouseLeftButtonDown += (_, e) => _pressedAt = e.GetPosition(list);
        list.PreviewMouseLeftButtonUp += OnReleased;
        list.PreviewMouseMove += OnMouseMove;
        list.LostMouseCapture += (_, e) =>
        {
            // The pressed button loses the mouse to the list when a drag begins, and that event passes here too.
            if (e.OriginalSource == list)
            {
                End(keep: false);
            }
        };
    }

    private IReorderable? Items => _list.ItemsSource as IReorderable;

    public static bool GetIsOn(DependencyObject element) => (bool)element.GetValue(IsOnProperty);

    public static void SetIsOn(DependencyObject element, bool value) => element.SetValue(IsOnProperty, value);

    private static void OnIsOnChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is ItemsControl list && (bool)e.NewValue)
        {
            _ = new DragToReorder(list);
        }
    }

    private static T? FindAncestor<T>(DependencyObject? element)
        where T : DependencyObject
    {
        while (element is not null and not T)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element as T;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_item is not null)
        {
            Follow();
            return;
        }

        var isDragging = _pressedAt is { } start
            && e.LeftButton == MouseButtonState.Pressed
            && (e.GetPosition(_list) - start).Length >= DistanceBeforeDragging;
        if (isDragging && Items is { CanReorder: true })
        {
            Begin(_pressedAt!.Value);
        }
    }

    private void Begin(Point pressedAt)
    {
        _pressedAt = null;
        var index = IndexAt(pressedAt);
        if (index < 0 || _list.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement item)
        {
            return;
        }

        _items = Items;
        _startIndex = _index = index;
        _item = item;
        _window = Window.GetWindow(_list);
        _page = FindAncestor<SmoothScrollViewer>(_list);
        _ghost = DragGhost.Show(_list, item, pressedAt - item.TranslatePoint(default, _list));
        Hold(item);

        // Captures take the click away from the button underneath, so dropping doesn't open the game.
        Mouse.Capture(_list, CaptureMode.SubTree);
        _window.PreviewKeyDown += OnKeyDown;
        _scrollTimer.Start();
        Follow();
    }

    private void Follow()
    {
        // The library may be read again during a drag. The places in the new list mean something else.
        if (Items != _items)
        {
            End(keep: false);
            return;
        }

        var mouse = Mouse.GetPosition(_list);
        _ghost!.MoveTo(mouse);
        var target = IndexAt(mouse);
        if (target >= 0 && target != _index && IsPastMiddle(target, mouse))
        {
            _items!.Move(_index, target);
            _index = target;
            _list.UpdateLayout();
            LetGo(_item!);
            _item = _list.ItemContainerGenerator.ContainerFromIndex(_index) as FrameworkElement ?? _item!;
            Hold(_item);
        }
    }

    /// <summary>Its place stays visible, and the list keeps it even when it scrolls out of sight.</summary>
    private static void Hold(FrameworkElement item)
    {
        item.Opacity = 0.2;
        VirtualizingPanel.SetIsContainerVirtualizable(item, false);
    }

    private static void LetGo(FrameworkElement item)
    {
        item.ClearValue(UIElement.OpacityProperty);
        item.ClearValue(VirtualizingPanel.IsContainerVirtualizableProperty);
    }

    /// <summary>Otherwise items of different widths would swap back and forth under a still mouse.</summary>
    private bool IsPastMiddle(int target, Point mouse)
    {
        var bounds = BoundsOf(target);
        if (Math.Abs(bounds.Width - _item!.ActualWidth) < 1)
        {
            return true;
        }

        var middle = bounds.X + (bounds.Width / 2);
        return target > _index ? mouse.X > middle : mouse.X < middle;
    }

    private int IndexAt(Point position)
    {
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (BoundsOf(i).Contains(position))
            {
                return i;
            }
        }

        return -1;
    }

    private Rect BoundsOf(int index) =>
        _list.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement { IsLoaded: true } container
            ? new Rect(container.TranslatePoint(default, _list), container.RenderSize)
            : Rect.Empty;

    private void ScrollNearEdge()
    {
        if (_page is null)
        {
            return;
        }

        var y = Mouse.GetPosition(_page).Y;
        var pastEdge = y < ScrollZone ? y - ScrollZone : Math.Max(0, y - (_page.ActualHeight - ScrollZone));
        if (pastEdge != 0)
        {
            _page.JumpBy(Math.Clamp(pastEdge / 6, -FastestScroll, FastestScroll));
            Follow();
        }
    }

    private void OnReleased(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = null;
        if (_item is not null)
        {
            e.Handled = true;
            End(keep: true);
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            End(keep: false);
        }
    }

    private void End(bool keep)
    {
        // Letting go of the mouse raises LostMouseCapture, which lands here again.
        if (_item is not { } item)
        {
            return;
        }

        _item = null;
        _scrollTimer.Stop();
        _window!.PreviewKeyDown -= OnKeyDown;
        _ghost!.Remove();
        LetGo(item);
        Mouse.Capture(null);

        if (_index == _startIndex || Items != _items)
        {
            return;
        }

        if (keep)
        {
            _items!.Commit();
        }
        else
        {
            _items!.Move(_index, _startIndex);
        }
    }
}
