using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

/// <summary>Keeps its content in the shape of a game cover, whatever width it gets.</summary>
internal sealed class CoverFrame : Decorator
{
    private const double Tall = 3d / 2;
    private const double Wide = 215d / 460;

    public static readonly DependencyProperty IsWideProperty = DependencyProperty.Register(
        nameof(IsWide),
        typeof(bool),
        typeof(CoverFrame),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>The shape of a shop's banner, for games without a real cover.</summary>
    public bool IsWide
    {
        get => (bool)GetValue(IsWideProperty);
        set => SetValue(IsWideProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var size = new Size(constraint.Width, constraint.Width * (IsWide ? Wide : Tall));
        Child?.Measure(size);
        return size;
    }
}
