using System.Text;

namespace Sofaside.Stores.Steam;

/// <summary>
/// A node in Valve's text format: <c>"key" "value"</c> or <c>"key" { ... }</c>. Keys ignore case, as Steam does.
/// </summary>
public sealed class ValveData
{
    private readonly Dictionary<string, ValveData> _children = new(StringComparer.OrdinalIgnoreCase);

    public string? Value { get; private init; }

    public IReadOnlyDictionary<string, ValveData> Children => _children;

    /// <summary>Follows a path of keys. Null when any part is missing.</summary>
    public ValveData? Find(params ReadOnlySpan<string> path)
    {
        var node = this;
        foreach (var key in path)
        {
            if (!node._children.TryGetValue(key, out node!))
            {
                return null;
            }
        }

        return node;
    }

    public string? Text(string key) => Find(key)?.Value;

    public long Number(string key) => long.TryParse(Text(key), out var number) ? number : 0;

    public static ValveData Parse(string text)
    {
        var position = 0;
        return ParseChildren(text, ref position, isRoot: true);
    }

    private static ValveData ParseChildren(string text, ref int position, bool isRoot)
    {
        var node = new ValveData();
        while (NextToken(text, ref position) is { } key)
        {
            if (key is "}")
            {
                return isRoot ? throw Damaged() : node;
            }

            var value = NextToken(text, ref position) ?? throw Damaged();
            node._children[Unquote(key)] = value is "{"
                ? ParseChildren(text, ref position, isRoot: false)
                : new ValveData { Value = Unquote(value) };
        }

        return isRoot ? node : throw Damaged();
    }

    /// <summary>A brace, or a string that keeps its opening quote so it can't be mistaken for one.</summary>
    private static string? NextToken(string text, ref int position)
    {
        while (position < text.Length)
        {
            var character = text[position++];
            switch (character)
            {
                case '{' or '}':
                    return character.ToString();
                case '"':
                    return ReadString(text, ref position);
                case '/' when position < text.Length && text[position] == '/':
                    var end = text.IndexOf('\n', position);
                    position = end < 0 ? text.Length : end;
                    break;
            }
        }

        return null;
    }

    private static string ReadString(string text, ref int position)
    {
        var result = new StringBuilder("\"");
        while (position < text.Length)
        {
            var character = text[position++];
            if (character == '"')
            {
                return result.ToString();
            }

            if (character == '\\' && position < text.Length)
            {
                character = text[position++] switch { 'n' => '\n', 't' => '\t', var other => other };
            }

            result.Append(character);
        }

        throw Damaged();
    }

    private static string Unquote(string token) => token[1..];

    private static InvalidDataException Damaged() => new("The Steam file is incomplete or damaged.");
}
