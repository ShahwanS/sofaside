using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Reading;

/// <summary>Asks stores for JSON on behalf of the signed-in user.</summary>
internal static class StoreRequests
{
    public static Task<JsonElement> GetAsync(
        this HttpClient http, string address, StoreSession? session, CancellationToken cancellation)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (session is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        }

        return http.ReadAsync(request, cancellation);
    }

    /// <summary>For requests that exchange a code or token: there, "bad request" means it isn't accepted.</summary>
    public static async Task<JsonElement> ReadSessionAsync(
        this HttpClient http, HttpRequestMessage request, CancellationToken cancellation)
    {
        try
        {
            return await http.ReadAsync(request, cancellation).ConfigureAwait(false);
        }
        catch (HttpRequestException problem) when (problem.StatusCode is HttpStatusCode.BadRequest
            or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new SignInRefusedException($"The store answered {(int)problem.StatusCode}.");
        }
    }

    /// <summary>A field without which there is no session.</summary>
    public static string Required(this JsonElement answer, string name) =>
        answer.Text(name) ?? throw new SignInRefusedException($"The store's answer has no {name}.");

    /// <summary>Asks for many things, a few at a time, and keeps the order.</summary>
    public static async Task<IReadOnlyList<T>> ForEachAsync<TItem, T>(
        IReadOnlyList<TItem> items, Func<TItem, CancellationToken, Task<T>> ask, CancellationToken cancellation)
    {
        var answers = new T[items.Count];
        var limits = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellation };
        await Parallel.ForAsync(0, items.Count, limits, async (index, token) =>
            answers[index] = await ask(items[index], token).ConfigureAwait(false)).ConfigureAwait(false);
        return answers;
    }

    private static async Task<JsonElement> ReadAsync(
        this HttpClient http, HttpRequestMessage request, CancellationToken cancellation)
    {
        using (request)
        {
            using var response = await http.SendAsync(request, cancellation).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var content = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(content, default, cancellation).ConfigureAwait(false);
            return document.RootElement.Clone();
        }
    }
}
