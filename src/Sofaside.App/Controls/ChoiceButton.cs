using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

/// <summary>
/// One of several choices, such as a tab. A plain button that can look selected, because a ToggleButton pressed by a
/// controller or screen reader changes its look without running its command.
/// </summary>
internal sealed class ChoiceButton : Button
{
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(
        nameof(IsSelected), typeof(bool), typeof(ChoiceButton), new PropertyMetadata(false));

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }
}
