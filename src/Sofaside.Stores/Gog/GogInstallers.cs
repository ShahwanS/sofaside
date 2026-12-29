using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>
/// GOG's offline installers, the same ones its website offers. Each file's address is asked for separately, and that
/// is the only question that needs a sign-in.
/// </summary>
public sealed class GogInstallers(HttpClient http) : IOffersInstallers
{
    private const string Products = "https://api.gog.com/products/";
    private const string OtherwiseIn = "en";

    public StoreId Store => StoreId.Gog;

    public async Task<IReadOnlyList<InstallerFile>> FindInstallerAsync(
        string storeGameId, StoreSession session, CancellationToken cancellation)
    {
        var address = $"{Products}{Uri.EscapeDataString(storeGameId)}?expand=downloads";
        var product = await http.GetAsync(address, null, cancellation).ConfigureAwait(false);
        return product.TryGetProperty("downloads", out var downloads)
            && Choose(downloads.Items("installers").ToList()) is { ValueKind: JsonValueKind.Object } installer
            ? await StoreRequests.ForEachAsync(
                installer.Items("files").ToList(), (file, token) => LocateAsync(file, session, token), cancellation)
                .ConfigureAwait(false)
            : [];
    }

    /// <summary>GOG makes its installers with Inno Setup, which documents these options.</summary>
    public string OptionsFor(string folder) => $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /DIR=\"{folder}\"";

    /// <summary>In the user's own language, otherwise in English, otherwise whatever there is.</summary>
    private static JsonElement Choose(IReadOnlyList<JsonElement> installers)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return installers
            .Where(installer => installer.Text("os") == "windows")
            .OrderByDescending(installer => installer.Text("language") == language)
            .ThenByDescending(installer => installer.Text("language") == OtherwiseIn)
            .FirstOrDefault();
    }

    private async Task<InstallerFile> LocateAsync(
        JsonElement file, StoreSession session, CancellationToken cancellation)
    {
        // The session goes along with this request, so it may only go to GOG.
        var link = file.Text("downlink");
        if (link?.StartsWith(Products, StringComparison.Ordinal) != true)
        {
            throw new InvalidDataException("GOG's answer has no usable address for a file.");
        }

        var answer = await http.GetAsync(link, session, cancellation).ConfigureAwait(false);
        if (!Uri.TryCreate(answer.Text("downlink"), UriKind.Absolute, out var address)
            || address.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException("GOG's answer has no safe address for a file.");
        }

        var description = await DescribeAsync(answer.Text("checksum"), cancellation).ConfigureAwait(false);
        var name = Path.GetFileName(
            (string?)description?.Attribute("name") ?? Uri.UnescapeDataString(address.AbsolutePath));
        var size = (long?)description?.Attribute("total_size") ?? (long)(file.Number("size") ?? 0);
        return new InstallerFile(name, address, size, (string?)description?.Attribute("md5"));
    }

    /// <summary>A small file next to each large one. Some old games don't have it.</summary>
    private async Task<XElement?> DescribeAsync(string? address, CancellationToken cancellation)
    {
        if (string.IsNullOrEmpty(address))
        {
            return null;
        }

        try
        {
            return XElement.Parse(await http.GetStringAsync(address, cancellation).ConfigureAwait(false));
        }
        catch (Exception problem) when (problem is XmlException
            or HttpRequestException { StatusCode: HttpStatusCode.NotFound or HttpStatusCode.Forbidden })
        {
            return null;
        }
    }
}
