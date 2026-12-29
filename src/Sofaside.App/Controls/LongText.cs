using System.Windows;
using System.Windows.Controls;
using Sofaside.Core.Text;

namespace Sofaside.App.Controls;

/// <summary>A store description with its headings and bullets.</summary>
internal sealed class LongText : StackPanel
{
    public static readonly DependencyProperty BlocksProperty = DependencyProperty.Register(
        nameof(Blocks),
        typeof(IReadOnlyList<TextBlockContent>),
        typeof(LongText),
        new PropertyMetadata(null, (element, _) => ((LongText)element).Show()));

    public IReadOnlyList<TextBlockContent>? Blocks
    {
        get => (IReadOnlyList<TextBlockContent>?)GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    private void Show()
    {
        Children.Clear();
        foreach (var block in Blocks ?? [])
        {
            Children.Add(ToTextBlock(block));
        }
    }

    private TextBlock ToTextBlock(TextBlockContent block) => block.Kind switch
    {
        BlockKind.Heading => new TextBlock
        {
            Text = block.Text,
            Style = (Style)FindResource("Body"),
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 12, 0, 10),
        },
        BlockKind.Bullet => new TextBlock
        {
            Text = "•  " + block.Text,
            Style = (Style)FindResource("Body"),
            LineHeight = 25,
            Margin = new Thickness(12, 0, 0, 6),
        },
        _ => new TextBlock
        {
            Text = block.Text,
            Style = (Style)FindResource("Body"),
            LineHeight = 25,
            Margin = new Thickness(0, 0, 0, 12),
        },
    };
}
