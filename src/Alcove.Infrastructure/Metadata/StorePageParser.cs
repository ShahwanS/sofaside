using System.Globalization;
using System.Net;
using System.Text.Json;
using Alcove.Core.Games;
using Alcove.Core.Text;

namespace Alcove.Infrastructure.Metadata;

/// <summary>Reads the "data" part of Steam's appdetails answer. Every field may be missing.</summary>
public static class StorePageParser
{
    public static StorePage Parse(JsonElement data) => new()
    {
        Summary = WebUtility.HtmlDecode(data.Text("short_description")),
        Background = data.Text("background_raw"),
        Screenshots = data.Items("screenshots").Select(shot => shot.Text("path_full")).OfType<string>().ToList(),
        Details = new GameDetails
        {
            Description = data.Text("about_the_game"),
            Released = ReadReleaseDate(data),
            Genres = data.Items("genres").Select(genre => genre.Text("description")).OfType<string>().ToList(),
            Developers = data.Texts("developers"),
            Publishers = data.Texts("publishers"),
            CriticScore = data.TryGetProperty("metacritic", out var critics) ? (int?)critics.Number("score") : null,
        },
    };

    private static DateOnly? ReadReleaseDate(JsonElement data) =>
        data.TryGetProperty("release_date", out var release)
        && DateOnly.TryParse(release.Text("date"), CultureInfo.InvariantCulture, out var date)
            ? date
            : null;
}
