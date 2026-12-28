using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Alcove.App.Controls;

namespace Alcove.App.Couch;

/// <summary>
/// Lays squares out in a row in which the chosen one is larger. One number, the position, says which that is. While
/// it glides from 2 to 3, the third square shrinks, the fourth grows and the row slides along.
/// </summary>
internal sealed class TileRow : Panel
{
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(TileRow), new PropertyMetadata(0, OnSelectedIndexChanged));

    private static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position),
        typeof(double),
        typeof(TileRow),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private const double Small = 92;
    private const double Large = 148;
    private const double Gap = 14;
    private const int GlideMilliseconds = 220;

    /// <summary>How many squares stay visible to the left of the chosen one.</summary>
    private const int KeptBefore = 1;

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    private double Position => (double)GetValue(PositionProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var (index, child) in InternalChildren.Cast<UIElement>().Index())
        {
            child.Measure(new Size(SideOf(index), SideOf(index)));
        }

        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, Large);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = -Math.Max(0, Position - KeptBefore) * (Small + Gap);
        foreach (var (index, child) in InternalChildren.Cast<UIElement>().Index())
        {
            var side = SideOf(index);
            child.Arrange(new Rect(left, 0, side, side));
            left += side + Gap;
        }

        return finalSize;
    }

    private static void OnSelectedIndexChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var row = (TileRow)element;
        var glides = Motion.IsOn && row.IsLoaded;
        row.BeginAnimation(
            PositionProperty,
            new DoubleAnimation((int)e.NewValue, TimeSpan.FromMilliseconds(glides ? GlideMilliseconds : 0))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
    }

    private double SideOf(int index) => Small + ((Large - Small) * Math.Max(0, 1 - Math.Abs(index - Position)));
}
