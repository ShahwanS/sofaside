namespace Sofaside.Core.Games;

/// <summary>Steam's public artwork, which needs no account.</summary>
public static class SteamPictures
{
    public const string Cover = "library_600x900_2x.jpg";
    public const string Hero = "library_hero.jpg";
    public const string Logo = "logo.png";

    public static string? Find(string? appId, string file) =>
        appId is null ? null : $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/{file}";
}
