using Sofaside.Core.Games;

namespace Sofaside.Stores.Steam;

/// <summary>Finds the pictures Steam already downloaded. Steam has moved them between folders over the years.</summary>
internal sealed class SteamArtwork(string steamFolder)
{
    private static readonly string[] Covers = ["library_600x900.jpg", "library_capsule.jpg"];

    public Artwork Find(string appId)
    {
        var folder = Path.Combine(steamFolder, "appcache", "librarycache", appId);
        if (!Directory.Exists(folder))
        {
            return Artwork.None;
        }

        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        return new Artwork(
            Covers.Select(Named).FirstOrDefault(path => path is not null),
            Named("library_hero.jpg"),
            Named("logo.png"));

        string? Named(string name) =>
            files.FirstOrDefault(path => Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
