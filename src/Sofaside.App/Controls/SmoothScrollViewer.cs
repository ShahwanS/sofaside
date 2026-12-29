using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Sofaside.App.Controls;

/// <summary>
/// Scrolls with a soft glide, and can hand its position to a view model so going back returns to the same place.
/// A sideways one leaves the mouse wheel to the page around it, unless Shift is held.
/// </summary>
internal sealed class SmoothScrollViewer : ScrollViewer
{
    public static readonly DependencyProperty IsSidewaysProperty = DependencyProperty.Register(
        nameof(IsSideways), typeof(bool), typeof(SmoothScrollViewer), new PropertyMetadata(false, OnDirectionChanged));

    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position),
        typeof(double),
        typeof(SmoothScrollViewer),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPositionChanged));

    private static readonly DependencyProperty GlideProperty = DependencyProperty.Register(
        "Glide", typeof(double), typeof(SmoothScrollViewer), new PropertyMetadata(0d, OnGlide));

    private static readonly TimeSpan WheelTime = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan PageTime = TimeSpan.FromMilliseconds(550);
    private const double WheelDistance = 1.3;
    private double _goal;
    private DoubleAnimation? _glide;

    public SmoothScrollViewer()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Loaded += (_, _) => ScrollToVerticalOffset(Position);
        DataContextChanged += (_, _) => StartOver();
    }

    public bool IsSideways
    {
        get => (bool)GetValue(IsSidewaysProperty);
        set => SetValue(IsSidewaysProperty, value);
    }

    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    private double Offset => IsSideways ? HorizontalOffset : VerticalOffset;

    private double Furthest => IsSideways ? ScrollableWidth : ScrollableHeight;

    /// <summary>Where a glide is heading, or the current place when there is none.</summary>
    public double Goal => _glide is null ? Offset : _goal;

    /// <summary>A longer way, as when paging through a row: it starts and ends gently.</summary>
    public void GlideTo(double offset) =>
        GlideTo(offset, PageTime, new CubicEase { EasingMode = EasingMode.EaseInOut });

    public void JumpBy(double distance)
    {
        StopGliding();
        JumpTo(Math.Clamp(Offset + distance, 0, Furthest));
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (IsSideways == (Keyboard.Modifiers == ModifierKeys.Shift))
        {
            GlideTo(Goal - (e.Delta * WheelDistance), WheelTime, new QuadraticEase());
            e.Handled = true;
        }
    }

    protected override void OnScrollChanged(ScrollChangedEventArgs e)
    {
        base.OnScrollChanged(e);
        if (IsLoaded && e.OriginalSource == this && !IsSideways && e.VerticalChange != 0)
        {
            Position = VerticalOffset;
        }
    }

    private static void OnPositionChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        // WPF reuses the page when one game leads to another, so the new game brings its own position.
        var viewer = (SmoothScrollViewer)element;
        if (viewer.VerticalOffset != (double)e.NewValue)
        {
            viewer.StopGliding();
            viewer.ScrollToVerticalOffset((double)e.NewValue);
        }
    }

    private static void OnGlide(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        // Stopping a glide resets the value to zero, which isn't a place to go to.
        var viewer = (SmoothScrollViewer)element;
        if (viewer._glide is not null)
        {
            viewer.JumpTo((double)e.NewValue);
        }
    }

    private static void OnDirectionChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var viewer = (SmoothScrollViewer)element;
        viewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        viewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
    }

    /// <summary>A strip that now shows another game's pictures begins at its first one.</summary>
    private void StartOver()
    {
        if (IsSideways)
        {
            StopGliding();
            ScrollToHorizontalOffset(0);
        }
    }

    private void GlideTo(double offset, TimeSpan time, IEasingFunction easing)
    {
        _goal = Math.Clamp(offset, 0, Furthest);
        if (!Motion.IsOn)
        {
            JumpTo(_goal);
            return;
        }

        var glide = new DoubleAnimation(Offset, _goal, time) { EasingFunction = easing };
        glide.Completed += (_, _) =>
        {
            // A newer glide may have taken over from this one.
            if (_glide == glide)
            {
                _glide = null;
            }
        };
        _glide = glide;
        BeginAnimation(GlideProperty, glide);
    }

    private void StopGliding()
    {
        _glide = null;
        BeginAnimation(GlideProperty, null);
    }

    private void JumpTo(double offset)
    {
        if (IsSideways)
        {
            ScrollToHorizontalOffset(offset);
        }
        else
        {
            ScrollToVerticalOffset(offset);
        }
    }
}
