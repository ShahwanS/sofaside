using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

/// <summary>Lays covers out in rows, stretching each a little so every row reaches the edge.</summary>
internal sealed class StretchingWrapPanel : Panel
{
    public static readonly DependencyProperty ItemWidthProperty = DependencyProperty.Register(
        nameof(ItemWidth),
        typeof(double),
        typeof(StretchingWrapPanel),
        new FrameworkPropertyMetadata(158d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private const double GapX = 18;
    private const double GapY = 22;

    /// <summary>The smallest width an item gets.</summary>
    public double ItemWidth
    {
        get => (double)GetValue(ItemWidthProperty);
        set => SetValue(ItemWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (columns, width) = Fit(availableSize.Width);
        double total = 0;
        foreach (var row in InternalChildren.Cast<UIElement>().Chunk(columns))
        {
            foreach (var child in row)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
            }

            total += row.Max(child => child.DesiredSize.Height) + GapY;
        }

        return new Size(availableSize.Width, total);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, width) = Fit(finalSize.Width);
        double top = 0;
        foreach (var row in InternalChildren.Cast<UIElement>().Chunk(columns))
        {
            var height = row.Max(child => child.DesiredSize.Height);
            foreach (var (column, child) in row.Index())
            {
                child.Arrange(new Rect(column * (width + GapX), top, width, height));
            }

            top += height + GapY;
        }

        return finalSize;
    }

    private (int Columns, double Width) Fit(double available)
    {
        var columns = Math.Max(1, (int)((available + GapX) / (ItemWidth + GapX)));
        return (columns, Math.Floor((available + GapX) / columns) - GapX);
    }
}
