using System.Net;

namespace Sofaside.Core.Text;

/// <summary>
/// A description as plain text a person can edit, and back to the HTML stores use. Headings start with "# " and
/// bullets with "- ".
/// </summary>
public static class DescriptionText
{
    private const string Heading = "# ";
    private const string Bullet = "- ";
    private const int ShortestDescription = 200;
    private const int LongestBeginning = 300;

    /// <summary>
    /// The first one with something to say. Some stores describe a game with pictures, and only a footnote is text.
    /// </summary>
    public static string? Choose(params IEnumerable<string?> choices)
    {
        var measured = choices.Select(html => (Html: html, Length: LengthOf(html))).ToList();
        return measured.FirstOrDefault(choice => choice.Length >= ShortestDescription).Html
            ?? measured.MaxBy(choice => choice.Length).Html;
    }

    /// <summary>The first paragraph, or as much of it as fits in a few lines.</summary>
    public static string? BeginningOf(IReadOnlyList<TextBlockContent> blocks)
    {
        var first = blocks.FirstOrDefault(block => block.Kind == BlockKind.Paragraph)?.Text;
        return first is { Length: > LongestBeginning }
            ? first[..first.LastIndexOf(' ', LongestBeginning)].TrimEnd(',', '.', ' ') + "…"
            : first;
    }

    public static string FromHtml(string? html) => string.Join('\n', DescriptionParser.Parse(html).Select(block =>
        block.Kind switch
        {
            BlockKind.Heading => Heading + block.Text,
            BlockKind.Bullet => Bullet + block.Text,
            _ => block.Text,
        }));

    public static string ToHtml(string text) => string.Concat(text
        .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line switch
        {
            _ when line.StartsWith(Heading, StringComparison.Ordinal) => Tag("h2", line[Heading.Length..]),
            _ when line.StartsWith(Bullet, StringComparison.Ordinal) => Tag("li", line[Bullet.Length..]),
            _ => Tag("p", line),
        }));

    private static int LengthOf(string? html) => DescriptionParser.Parse(html).Sum(block => block.Text.Length);

    private static string Tag(string name, string text) => $"<{name}>{WebUtility.HtmlEncode(text)}</{name}>";
}
