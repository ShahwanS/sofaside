using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Sofaside.App.Controls;

namespace Sofaside.App.Couch;

/// <summary>
/// Lays covers out in a row in which the chosen one is larger. One number, the position, says which that is. While
/// it glides from 2 to 3, the third cover shrinks, the fourth grows and the row slides along.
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

    /// <summary>The shape of a cover. Any other would cut off the title of some games.</summary>
    private const double HeightPerWidth = 1.5;

    private const double Gap = 14;
    private const int GlideMilliseconds = 220;

    /// <summary>How many covers stay visible to the left of the chosen one.</summary>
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
            child.Measure(new Size(WidthOf(index), WidthOf(index) * HeightPerWidth));
        }

        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, Large * HeightPerWidth);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = -Math.Max(0, Position - KeptBefore) * (Small + Gap);
        foreach (var (index, child) in InternalChildren.Cast<UIElement>().Index())
        {
            var width = WidthOf(index);
            child.Arrange(new Rect(left, 0, width, width * HeightPerWidth));
            left += width + Gap;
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

    private double WidthOf(int index) => Small + ((Large - Small) * Math.Max(0, 1 - Math.Abs(index - Position)));
}
