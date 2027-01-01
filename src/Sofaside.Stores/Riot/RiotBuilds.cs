using System.Text.Json;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Riot;

/// <summary>
/// The list of newest versions that Riot's client reads. It is open to everyone, but Riot doesn't document it. The
/// client's own notes on this PC are only as new as the last time it ran.
/// </summary>
public sealed class RiotBuilds(HttpClient http)
{
    private const string Address = "https://clientconfig.rpg.riotgames.com/api/v1/config/public?namespace=";

    /// <param name="product">A name like "valorant.live".</param>
    /// <param name="versions">Gets the answer.</param>
    /// <param name="cancellation">Stops asking.</param>
    public async Task FindVersionsAsync(string product, PublishedVersions versions, CancellationToken cancellation)
    {
        if (product.Split('.') is not [var name, var line])
        {
            return;
        }

        var list = $"keystone.products.{name}.patchlines";
        var json = await http.GetStringAsync($"{Address}{Uri.EscapeDataString(list)}", cancellation)
            .ConfigureAwait(false);
        using var answer = JsonDocument.Parse(json);
        if (!answer.RootElement.TryGetProperty($"{list}.{line}", out var published))
        {
            return;
        }

        // Regions can get a version at different times. Any of them counts as the newest.
        var newest = published.GetProperty("platforms").GetProperty("win").Items("configurations")
            .SelectMany(region => region.Items("patch_artifacts").Append(region))
            .Select(part => part.Text("patch_url"))
            .Where(address => !string.IsNullOrEmpty(address))
            .ToHashSet();
        if (newest.Count > 0)
        {
            versions.Set(product, installed => !newest.Contains(installed));
        }
    }
}
