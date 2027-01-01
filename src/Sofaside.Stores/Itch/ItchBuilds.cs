using System.Text.Json;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Itch;

/// <summary>An installed game: which of its downloads it came from, and the version its maker gave it.</summary>
public sealed record ItchBuild(string Game, string Channel, string Version);

/// <summary>Asks itch.io for the newest version of a game, at an address made for the game's own makers.</summary>
public sealed class ItchBuilds(HttpClient http)
{
    private const string Address = "https://itch.io/api/1/x/wharf/latest";

    public async Task FindVersionAsync(ItchBuild build, PublishedVersions versions, CancellationToken cancellation)
    {
        var address = $"{Address}?game_id={Uri.EscapeDataString(build.Game)}"
            + $"&channel_name={Uri.EscapeDataString(build.Channel)}";
        var json = await http.GetStringAsync(address, cancellation).ConfigureAwait(false);
        using var answer = JsonDocument.Parse(json);
        if (answer.RootElement.Text("latest") is { Length: > 0 } newest)
        {
            versions.Set(build.Game, installed => installed != newest);
        }
    }
}
