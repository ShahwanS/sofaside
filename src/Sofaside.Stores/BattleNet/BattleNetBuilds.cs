using System.Globalization;
using System.Text.RegularExpressions;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.BattleNet;

/// <summary>
/// The list of newest versions that Battle.net itself reads. It is open to everyone, but Blizzard doesn't document it.
/// Battle.net's own notes on this PC are only as new as the last time it ran.
/// </summary>
public sealed partial class BattleNetBuilds(HttpClient http)
{
    private const string Address = "https://us.version.battle.net/v2/products/";

    /// <param name="game">What Battle.net calls the game when starting it.</param>
    /// <param name="folder">Where it is installed.</param>
    /// <param name="versions">Gets the answer.</param>
    /// <param name="cancellation">Stops asking.</param>
    public async Task FindVersionsAsync(
        string game, string folder, PublishedVersions versions, CancellationToken cancellation)
    {
        if (ReadInstalled(folder, game) is not { } installed)
        {
            return;
        }

        var address = $"{Address}{Uri.EscapeDataString(installed.Product)}/versions";
        var table = ReadTable(await http.GetStringAsync(address, cancellation).ConfigureAwait(false));
        var newest = table.FirstOrDefault(row => row.GetValueOrDefault("Region") == installed.Region);
        if (long.TryParse(newest?.GetValueOrDefault("BuildId"), CultureInfo.InvariantCulture, out var build))
        {
            versions.Set(game, version => BuildOf(version) < build);
        }
    }

    /// <summary>The version in a game's folder, or null when it doesn't say.</summary>
    public static string? FindInstalled(string folder, string game) => ReadInstalled(folder, game)?.Version;

    /// <summary>Some games share a folder, such as the versions of World of Warcraft. Then the name decides.</summary>
    private static InstalledBuild? ReadInstalled(string folder, string game)
    {
        var file = Path.Combine(folder, ".build.info");
        if (!File.Exists(file))
        {
            return null;
        }

        var active = ReadTable(File.ReadAllText(file))
            .Where(row => row.GetValueOrDefault("Active") == "1")
            .Select(row => new InstalledBuild(
                row.GetValueOrDefault("Product") ?? "",
                row.GetValueOrDefault("Branch") ?? "",
                row.GetValueOrDefault("Version") ?? ""))
            .Where(build => build.Product.Length > 0)
            .ToList();
        return active.Count == 1
            ? active[0]
            : active.Find(build => build.Product.Equals(game, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>"2.22.0.0.148915" ends with a number that grows with every build.</summary>
    private static long? BuildOf(string version) =>
        long.TryParse(LastNumber().Match(version).Value, CultureInfo.InvariantCulture, out var build) ? build : null;

    /// <summary>Both lists have a first line with names like "Region!STRING:0", and lines of remarks.</summary>
    private static List<Dictionary<string, string>> ReadTable(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith('#'))
            .Select(line => line.Split('|'))
            .ToList();
        if (lines.Count == 0)
        {
            return [];
        }

        var names = lines[0].Select(name => name.Split('!')[0]).Distinct().ToList();
        return lines.Skip(1)
            .Select(cells => names.Zip(cells).ToDictionary(cell => cell.First, cell => cell.Second))
            .ToList();
    }

    [GeneratedRegex(@"\d+$")]
    private static partial Regex LastNumber();

    private sealed record InstalledBuild(string Product, string Region, string Version);
}
