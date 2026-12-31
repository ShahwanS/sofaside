using System.Net;
using System.Text.RegularExpressions;

namespace Sofaside.Core.Text;

/// <summary>Compares game titles the way people do: without symbols, case or edition names.</summary>
public static partial class TitleMatcher
{
    private static readonly string[] Editions =
    [
        "remastered", "legacy edition", "enhanced edition", "definitive edition", "complete edition",
        "game of the year edition", "goty edition", "goty", "standard edition", "gold edition",
        "deluxe edition", "directors cut",
    ];

    /// <summary>Lower case letters and digits separated by single spaces.</summary>
    public static string Simplify(string title)
    {
        var withoutMarks = Marks().Replace(WebUtility.HtmlDecode(title).ToLowerInvariant(), "");
        return Separators().Replace(withoutMarks, " ").Trim();
    }

    public static string WithoutEdition(string title)
    {
        var simple = Simplify(title);
        while (Editions.FirstOrDefault(name => simple.EndsWith(" " + name, StringComparison.Ordinal)) is { } edition)
        {
            simple = simple[..^edition.Length].Trim();
        }

        return simple;
    }

    /// <summary>The candidate with the same title. An exact match beats one that differs only by edition.</summary>
    public static T? FindMatch<T>(string title, IReadOnlyCollection<T> candidates, Func<T, string> titleOf)
        where T : class =>
        candidates.FirstOrDefault(candidate => Simplify(titleOf(candidate)) == Simplify(title))
        ?? candidates.FirstOrDefault(candidate => WithoutEdition(titleOf(candidate)) == WithoutEdition(title));

    [GeneratedRegex("[™®©'’]")]
    private static partial Regex Marks();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Separators();
}
