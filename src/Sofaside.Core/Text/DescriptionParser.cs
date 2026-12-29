using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Sofaside.Core.Text;

public enum BlockKind
{
    Paragraph,
    Heading,
    Bullet,
}

public sealed record TextBlockContent(BlockKind Kind, string Text);

/// <summary>Turns a store's HTML description into plain paragraphs, headings and bullets.</summary>
public static partial class DescriptionParser
{
    public static IReadOnlyList<TextBlockContent> Parse(string? html)
    {
        var blocks = new List<TextBlockContent>();
        if (string.IsNullOrWhiteSpace(html))
        {
            return blocks;
        }

        var text = new StringBuilder();
        var kind = BlockKind.Paragraph;
        foreach (Match token in TagOrText().Matches(NotForReading().Replace(html, "")))
        {
            if (!token.Groups["tag"].Success)
            {
                text.Append(token.Value);
                continue;
            }

            var opens = token.Groups["close"].Length == 0;
            switch (token.Groups["tag"].Value.ToLowerInvariant())
            {
                case "h1" or "h2" or "h3" or "h4":
                    EndBlock();
                    kind = opens ? BlockKind.Heading : BlockKind.Paragraph;
                    break;
                case "li":
                    EndBlock();
                    kind = opens ? BlockKind.Bullet : BlockKind.Paragraph;
                    break;
                case "br":
                    EndBlock();
                    break;
                case "p" or "div" or "ul" or "ol" or "tr":
                    EndBlock();
                    kind = kind == BlockKind.Heading ? BlockKind.Paragraph : kind;
                    break;
            }
        }

        EndBlock();
        return blocks;

        void EndBlock()
        {
            var clean = Whitespace().Replace(WebUtility.HtmlDecode(text.ToString()), " ").Trim();
            text.Clear();
            if (clean.Length > 0)
            {
                blocks.Add(new TextBlockContent(kind, clean));
            }
        }
    }

    [GeneratedRegex(@"<(script|style|video)\b.*?</\1>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex NotForReading();

    [GeneratedRegex("<(?<close>/?)(?<tag>[a-zA-Z0-9]+)[^>]*>|[^<]+|<")]
    private static partial Regex TagOrText();

    [GeneratedRegex(@"[\s\u00A0]+")]
    private static partial Regex Whitespace();
}
