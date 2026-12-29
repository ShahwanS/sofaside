using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Sofaside.Screens;

/// <summary>Where the buttons are in a picture, so the download page can let visitors press them.</summary>
internal static class Places
{
    /// <summary>Adds one line per button: the picture, the button's name, and left, top, width and height.</summary>
    public static void Note(string file, string picture, FrameworkElement root)
    {
        var area = root.LayoutTransform.TransformBounds(new Rect(root.RenderSize));
        File.AppendAllLines(file, Tour.FindAll<ButtonBase>(root)
            .Where(button => button.IsVisible && NameOf(button).Length > 0)
            .Select(button =>
            {
                var place = root.LayoutTransform.TransformBounds(
                    button.TransformToAncestor(root).TransformBounds(new Rect(button.RenderSize)));
                place.Intersect(area);
                return (Name: NameOf(button), Place: place);
            })
            .Where(button => button.Place is { IsEmpty: false, Width: > 8, Height: > 8 })
            .Select(button => string.Create(
                CultureInfo.InvariantCulture,
                $"{picture}\t{button.Name}\t{button.Place.X:0}\t{button.Place.Y:0}\t{button.Place.Width:0}\t"
                + $"{button.Place.Height:0}")));
    }

    private static string NameOf(ButtonBase button) =>
        AutomationProperties.GetName(button) is { Length: > 0 } name ? name : button.Content as string ?? "";
}
