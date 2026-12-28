using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Alcove.Core.Text;

namespace Alcove.Infrastructure.Updates;

/// <summary>A newer Alcove that can be downloaded.</summary>
/// <param name="Version">Its version.</param>
/// <param name="Address">The zip.</param>
/// <param name="Sha256">What the zip has to add up to.</param>
/// <param name="Size">In bytes, or 0 when GitHub doesn't say.</param>
public sealed record Update(Version Version, Uri Address, string Sha256, long Size);

/// <summary>Asks GitHub for the newest released version. Only the downloads are public there, not the code.</summary>
public sealed class UpdateSource(HttpClient http)
{
    /// <summary>For people who have to download it themselves.</summary>
    public const string Page = "https://github.com/ShahwanS/alcove-downloads/releases/latest";

    internal const string Address = "https://api.github.com/repos/ShahwanS/alcove-downloads/releases/latest";

    /// <returns>Null when there is nothing newer.</returns>
    public async Task<Update?> FindAsync(Version current, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Address);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Alcove", current.ToString()));
        using var response = await http.SendAsync(request, cancellation).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // Nothing was ever released.
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var content = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var release = await JsonDocument.ParseAsync(content, default, cancellation).ConfigureAwait(false);
        return Read(release.RootElement) is { } newest && newest.Version > current ? newest : null;
    }

    /// <summary>A release without a zip, or without its checksum, isn't one that can be trusted.</summary>
    private static Update? Read(JsonElement release)
    {
        const string sumStart = "sha256:";
        if (!Version.TryParse(release.Text("tag_name")?.TrimStart('v'), out var version))
        {
            return null;
        }

        return release.Items("assets")
            .Where(file => file.Text("name")?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true)
            .Select(file => (
                Address: file.Text("browser_download_url"),
                Sum: file.Text("digest"),
                Size: (long)(file.Number("size") ?? 0)))
            .Where(file => file.Address?.StartsWith("https://github.com/", StringComparison.Ordinal) == true
                && file.Sum?.StartsWith(sumStart, StringComparison.Ordinal) == true)
            .Select(file => new Update(version, new Uri(file.Address!), file.Sum![sumStart.Length..], file.Size))
            .FirstOrDefault();
    }
}
