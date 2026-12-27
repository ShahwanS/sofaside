using System.Windows;
using System.Windows.Controls;
using Alcove.Core.Text;

namespace Alcove.App.Controls;

/// <summary>A store description. Shows the beginning, and the rest when asked.</summary>
internal sealed class LongText : StackPanel
{
    public static readonly DependencyProperty BlocksProperty = DependencyProperty.Register(
        nameof(Blocks),
        typeof(IReadOnlyList<TextBlockContent>),
        typeof(LongText),
        new PropertyMetadata(null, (element, _) => ((LongText)element).ShowBeginning()));

    private const int BeginningLength = 700;

    public IReadOnlyList<TextBlockContent>? Blocks
    {
        get => (IReadOnlyList<TextBlockContent>?)GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    private static int CountBeginning(IReadOnlyList<TextBlockContent> blocks)
    {
        var length = 0;
        var count = blocks.TakeWhile(block => (length += block.Text.Length) < BeginningLength).Count() + 1;
        count = Math.Min(count, blocks.Count);

        // A heading without the text below it would look like a mistake.
        return count > 1 && count < blocks.Count && blocks[count - 1].Kind == BlockKind.Heading ? count - 1 : count;
    }

    private void ShowBeginning()
    {
        Children.Clear();
        if (Blocks is not { Count: > 0 } blocks)
        {
            Children.Add(new TextBlock
            {
                Text = "There's no description for this one.",
                Style = (Style)FindResource("Secondary"),
            });
            return;
        }

        var beginning = CountBeginning(blocks);
        Add(blocks.Take(beginning));
        if (beginning == blocks.Count)
        {
            return;
        }

        var more = new Button
        {
            Content = "Read more",
            Style = (Style)FindResource("Chip"),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        more.Click += (_, _) =>
        {
            Children.Remove(more);
            Add(blocks.Skip(beginning));
        };
        Children.Add(more);
    }

    private void Add(IEnumerable<TextBlockContent> blocks)
    {
        foreach (var block in blocks)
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
            Style = (Style)FindResource("Secondary"),
            LineHeight = 25,
            Margin = new Thickness(12, 0, 0, 6),
        },
        _ => new TextBlock
        {
            Text = block.Text,
            Style = (Style)FindResource("Secondary"),
            LineHeight = 25,
            Margin = new Thickness(0, 0, 0, 12),
        },
    };
}
