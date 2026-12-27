using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Alcove.App.Controls;

/// <summary>A titled row that scrolls sideways, with arrows when there is more to see.</summary>
internal sealed class Strip : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(Strip), new PropertyMetadata(""));

    public static readonly DependencyProperty CanScrollProperty = DependencyProperty.Register(
        nameof(CanScroll), typeof(bool), typeof(Strip), new PropertyMetadata(false));

    private const double PartOfWidth = 0.8;

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public bool CanScroll
    {
        get => (bool)GetValue(CanScrollProperty);
        set => SetValue(CanScrollProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        var scroll = (SmoothScrollViewer)GetTemplateChild("PART_Scroll");
        var back = (ButtonBase)GetTemplateChild("PART_Back");
        var more = (ButtonBase)GetTemplateChild("PART_More");
        back.Click += (_, _) => scroll.GlideBy(-scroll.ViewportWidth * PartOfWidth);
        more.Click += (_, _) => scroll.GlideBy(scroll.ViewportWidth * PartOfWidth);
        scroll.ScrollChanged += (_, _) => CanScroll = scroll.ScrollableWidth > 1;
    }
}
