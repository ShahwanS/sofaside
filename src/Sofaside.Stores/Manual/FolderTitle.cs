using System.Text.RegularExpressions;

namespace Sofaside.Stores.Manual;

/// <summary>Turns a folder's name into a title: "RedDeadRedemption2" becomes "Red Dead Redemption 2".</summary>
public static partial class FolderTitle
{
    public static string Tidy(string folder)
    {
        var title = Brackets().Replace(folder, " ");
        title = title.Contains(' ') ? title : title.Replace('-', ' ').Replace('.', ' ');
        title = Version().Replace(title.Replace('_', ' '), " ");
        title = title.Trim().Contains(' ') ? title : JoinedWords().Replace(title, " ");
        title = Spaces().Replace(title, " ").Trim(' ', '-');
        return title.Length > 0 ? title : folder;
    }

    [GeneratedRegex(@"\[[^\]]*\]|\([^)]*\)")]
    private static partial Regex Brackets();

    /// <summary>A version or the name of a download site, and everything after it.</summary>
    [GeneratedRegex(
        @"\s+((version\s+)?v\d+([ .]\d+)*[a-z]?|build\s*\d+|\S*(repack|ankergames|steamrip)).*$",
        RegexOptions.IgnoreCase)]
    private static partial Regex Version();

    [GeneratedRegex(@"(?<=\p{Ll})(?=[\p{Lu}\d])|(?<=\p{Lu})(?=\p{Lu}\p{Ll})")]
    private static partial Regex JoinedWords();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
