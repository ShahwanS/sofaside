using System.Windows;

namespace Sofaside.App.Input;

/// <summary>
/// Says whether focus should be drawn. Set on the window: on while a keyboard or controller is in use,
/// off when the mouse moves.
/// </summary>
internal static class FocusRing
{
    public static readonly DependencyProperty IsShownProperty = DependencyProperty.RegisterAttached(
        "IsShown",
        typeof(bool),
        typeof(FocusRing),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsShown(DependencyObject element) => (bool)element.GetValue(IsShownProperty);

    public static void SetIsShown(DependencyObject element, bool value) => element.SetValue(IsShownProperty, value);
}
