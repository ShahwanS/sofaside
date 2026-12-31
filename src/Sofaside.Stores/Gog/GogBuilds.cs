using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>
/// The list of a game's versions that GOG Galaxy itself reads. It is open to everyone, but GOG doesn't document it.
/// </summary>
public sealed class GogBuilds(HttpClient http)
{
    private const string Address = "https://content-system.gog.com/products/";

    public async Task FindVersionsAsync(string game, PublishedVersions versions, CancellationToken cancellation)
    {
        var address = $"{Address}{Uri.EscapeDataString(game)}/os/windows/builds?generation=2";
        var answer = await http.GetAsync(address, session: null, cancellation).ConfigureAwait(false);

        // A branch is a test version, or an old one that someone chose on purpose.
        var builds = answer.Items("items").ToLookup(build => build.Text("branch") is null, NumberOf);
        var known = builds[true].OfType<long>().ToList();
        if (known.Count > 0)
        {
            versions.Set(game, installed => IsOld(installed, known, builds[false]));
        }
    }

    /// <summary>
    /// The numbers grow with time. GOG drops old versions from its list, so one from before the list is old too. One
    /// that is missing in between may be a test version that isn't public.
    /// </summary>
    private static bool IsOld(string installed, List<long> known, IEnumerable<long?> branches) =>
        long.TryParse(installed, CultureInfo.InvariantCulture, out var number)
        && !branches.Contains(number)
        && (number < known.Min() || (known.Contains(number) && number < known.Max()));

    private static long? NumberOf(JsonElement build) =>
        build.Flag("public") && long.TryParse(build.Text("build_id"), CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
