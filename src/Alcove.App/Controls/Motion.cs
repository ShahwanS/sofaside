using System.Windows;
using System.Windows.Media.Animation;

namespace Alcove.App.Controls;

/// <summary>Short animations that switch off when Windows' own "animation effects" setting is off.</summary>
internal static class Motion
{
    public static bool IsOn => SystemParameters.ClientAreaAnimation;

    public static void FadeTo(this UIElement element, double opacity, int milliseconds)
    {
        if (!IsOn)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = opacity;
            return;
        }

        element.BeginAnimation(
            UIElement.OpacityProperty,
            new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(milliseconds)));
    }
}
