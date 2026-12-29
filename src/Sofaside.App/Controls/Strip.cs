using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Sofaside.App.Controls;

/// <summary>A titled row that pages sideways, with arrows when there is more to see.</summary>
internal sealed class Strip : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(Strip), new PropertyMetadata(""));

    public static readonly DependencyProperty CanScrollProperty = DependencyProperty.Register(
        nameof(CanScroll), typeof(bool), typeof(Strip), new PropertyMetadata(false));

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
        back.Click += (_, _) => TurnPage(scroll, -1);
        more.Click += (_, _) => TurnPage(scroll, 1);
        scroll.ScrollChanged += (_, _) =>
        {
            CanScroll = scroll.ScrollableWidth > 1;
            back.IsEnabled = scroll.HorizontalOffset > 1;
            more.IsEnabled = scroll.HorizontalOffset < scroll.ScrollableWidth - 1;
        };
    }

    /// <summary>Moves by as many whole items as fit, so a page never begins in the middle of a cover.</summary>
    private static void TurnPage(SmoothScrollViewer scroll, int direction)
    {
        var row = FindPanel(scroll);
        var margins = row is null ? 0 : row.Margin.Left + row.Margin.Right;
        var item = row is { Children.Count: > 0 } ? row.Children[0].RenderSize.Width : 0;
        if (row is { Children.Count: > 1 })
        {
            item = row.Children[1].TranslatePoint(default, row).X - row.Children[0].TranslatePoint(default, row).X;
        }

        var page = item > 0 ? Math.Max(1, Math.Floor((scroll.ViewportWidth - margins) / item)) * item
            : scroll.ViewportWidth;
        scroll.GlideTo(item > 0 ? (Math.Round(scroll.Goal / item) * item) + (direction * page)
            : scroll.Goal + (direction * page));
    }

    private static Panel? FindPanel(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if ((child as StackPanel ?? FindPanel(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
