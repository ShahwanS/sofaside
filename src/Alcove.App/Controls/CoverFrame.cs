using System.Windows;
using System.Windows.Controls;

namespace Alcove.App.Controls;

/// <summary>Keeps its content in the 2:3 shape of a game cover, whatever width it gets.</summary>
internal sealed class CoverFrame : Decorator
{
    private const double HeightPerWidth = 1.5;

    protected override Size MeasureOverride(Size constraint)
    {
        var size = new Size(constraint.Width, constraint.Width * HeightPerWidth);
        Child?.Measure(size);
        return size;
    }
}
