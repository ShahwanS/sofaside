using System.Text.RegularExpressions;
using Alcove.Core.Text;

namespace Alcove.Stores.Manual;

/// <summary>
/// Looks for games in folders the user chose. Each folder directly inside is one possible game. It only reads names
/// and sizes: no program is opened or started.
/// </summary>
public static partial class FolderScanner
{
    /// <summary>Unreal games keep their program three folders down, and downloads often add one around that.</summary>
    private static readonly EnumerationOptions Deep = new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = 4,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    private static readonly EnumerationOptions Shallow = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = Deep.AttributesToSkip,
    };

    /// <param name="roots">The folders the user chose. Missing ones, like an unplugged drive, are passed over.</param>
    /// <param name="known">Folders of games in the library, and folders the user doesn't want to see.</param>
    /// <param name="cancellation">Stops the search.</param>
    public static IReadOnlyList<FolderGame> Find(
        IEnumerable<string> roots,
        IReadOnlyCollection<string> known,
        CancellationToken cancellation)
    {
        var found = new List<FolderGame>();
        foreach (var root in roots.Select(path => new DirectoryInfo(path)).Where(root => root.Exists))
        {
            // Someone may choose the game's own folder instead of the one around it.
            var isGame = root.EnumerateFiles("*", Shallow).Any(file => GameFile().IsMatch(file.Name));
            foreach (var folder in isGame ? [root] : root.EnumerateDirectories("*", Shallow))
            {
                cancellation.ThrowIfCancellationRequested();
                if (!OtherFolder().IsMatch(folder.Name)
                    && !known.Any(path => Overlap(path, folder.FullName))
                    && Describe(folder) is { } game)
                {
                    found.Add(game);
                }
            }
        }

        return found.DistinctBy(game => game.Folder, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The program that most likely starts the game in this folder.</summary>
    public static string? FindProgram(string gameFolder) =>
        Directory.Exists(gameFolder) ? Describe(new DirectoryInfo(gameFolder))?.Program : null;

    private static bool Overlap(string a, string b)
    {
        a = Path.TrimEndingDirectorySeparator(a) + "\\";
        b = Path.TrimEndingDirectorySeparator(b) + "\\";
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase)
            || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }

    private static FolderGame? Describe(DirectoryInfo folder)
    {
        var files = folder.EnumerateFiles("*", Deep).ToList();
        var programs = files
            .Where(file => file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
            .Where(file => !HelperProgram().IsMatch(file.Name))
            .Where(file => !HelperFolder().IsMatch(Path.GetRelativePath(folder.FullName, file.DirectoryName!)))
            .ToList();
        if (programs.Count == 0)
        {
            return null;
        }

        var own = Unwrap(folder, programs);
        var name = FolderTitle.Tidy(own.Name);
        var program = programs
            .OrderBy(file => Path.GetRelativePath(own.FullName, file.FullName).Count(letter => letter == '\\'))
            .ThenByDescending(file => IsNamedAfter(file, name))
            .ThenByDescending(file => file.Name.Contains("launcher", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(file => file.Length)
            .First();
        return new FolderGame(
            own.FullName, name, program.FullName, files.Any(file => GameFile().IsMatch(file.Name)));
    }

    /// <summary>Goes past a folder that only holds the game's real folder.</summary>
    private static DirectoryInfo Unwrap(DirectoryInfo folder, List<FileInfo> programs)
    {
        var inside = programs
            .Select(file => Path.GetRelativePath(folder.FullName, file.FullName).Split('\\'))
            .ToList();
        var first = inside[0][0];
        var isWrapper = inside.All(parts => parts.Length > 1 && parts[0] == first)
            && inside.Any(parts => parts.Length == 2)
            && !TechnicalFolder().IsMatch(first);
        return isWrapper ? new DirectoryInfo(Path.Combine(folder.FullName, first)) : folder;
    }

    private static bool IsNamedAfter(FileInfo program, string name) =>
        Compact(Path.GetFileNameWithoutExtension(program.Name)) == Compact(name);

    private static string Compact(string title) => TitleMatcher.Simplify(title).Replace(" ", "");

    /// <summary>Files that come with game engines and stores, and not with other programs.</summary>
    [GeneratedRegex(
        @"^(steam_api(64)?\.dll|steam_appid\.txt|steam_emu\.ini|UnityPlayer\.dll|EOSSDK-Win(32|64)-Shipping\.dll"
        + @"|goggame-.*\.info|bink2?w(32|64)\.dll|fmod(ex|studio|64)?.*\.dll|PhysX.*\.dll|GFSDK_.*\.dll"
        + @"|amd_ags_x64\.dll|oo2core_.*\.dll|galaxy(64)?\.dll|.*-Win64-Shipping\.exe|data\.win|.*\.(rpf|pck|vpk))$",
        RegexOptions.IgnoreCase)]
    private static partial Regex GameFile();

    [GeneratedRegex(
        @"^(unins|setup|install|vc_?redist|dxsetup|dxwebsetup|dotnet|oalinst|physx|eac|beservice|touchup|cleanup)"
        + @"|crash|crs-|breakpad|redist|easyanticheat|webhelper|cefprocess|subprocess|sfv|_setup|installer",
        RegexOptions.IgnoreCase)]
    private static partial Regex HelperProgram();

    [GeneratedRegex(
        @"(^|\\)(_?(common)?redist(ributables)?|_update[^\\]*|__installer|directx|dotnet|vcredist|support|md5"
        + @"|crashpad|mono(bleedingedge)?|tools)(\\|$)",
        RegexOptions.IgnoreCase)]
    private static partial Regex HelperFolder();

    [GeneratedRegex(@"^(bin|binaries|game|system|win(32|64|dows)?|x(64|86)|build|release)$", RegexOptions.IgnoreCase)]
    private static partial Regex TechnicalFolder();

    /// <summary>Windows' own folders and stores, whose games are found through the store.</summary>
    [GeneratedRegex(
        @"^(windows(apps)?|program files.*|programdata|users|\$.*|system volume information|xboxgames|steam(library)?"
        + @"|epic games|gog galaxy|battle\.net|riot games|ubisoft.*|ea (games|desktop)|playnite|alcove)$",
        RegexOptions.IgnoreCase)]
    private static partial Regex OtherFolder();
}
