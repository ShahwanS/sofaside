using System.Windows;
using System.Windows.Media.Animation;

namespace Sofaside.App.Controls;

/// <summary>Short animations that switch off when Windows' own "animation effects" setting is off.</summary>
internal static class Motion
{
    public static bool IsOn => SystemParameters.ClientAreaAnimation;

    /// <summary>Starts from nothing every time, also when an earlier fade still holds the element visible.</summary>
    public static void FadeIn(this UIElement element, int milliseconds)
    {
        element.BeginAnimation(UIElement.OpacityProperty, null);
        element.Opacity = IsOn ? 0 : 1;
        element.FadeTo(1, milliseconds);
    }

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
