using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Reading;

/// <summary>Keeps what a store said about each game, so it is only asked once. Holds nothing personal.</summary>
/// <param name="folder">Where the answers are.</param>
/// <param name="freshFor">When to ask again, or null when the answer never changes.</param>
internal sealed class AnswerCache(string folder, TimeSpan? freshFor = null)
{
    /// <summary>A game that a shop doesn't have today may be there next month.</summary>
    public static readonly TimeSpan NamesChangeAfter = TimeSpan.FromDays(14);

    /// <summary>An id for a question about a name, which may have any letters in it.</summary>
    public static string IdFor(string name) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(TitleMatcher.Simplify(name))))[..40];

    public async Task<JsonElement?> GetAsync(string id, Func<Task<JsonElement?>> ask)
    {
        // The id becomes a file name, and it comes from outside.
        if (id.Length == 0 || !id.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            return await ask().ConfigureAwait(false);
        }

        var path = Path.Combine(folder, id + ".json");
        if (IsFresh(path) && Load(path) is { } saved)
        {
            return saved;
        }

        var answer = await ask().ConfigureAwait(false);
        if (answer is { } fresh)
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(path, fresh.GetRawText()).ConfigureAwait(false);
        }

        return answer;
    }

    private bool IsFresh(string path) =>
        freshFor is null || DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < freshFor;

    private static JsonElement? Load(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            return document.RootElement.Clone();
        }
        catch (Exception problem) when (problem is IOException or JsonException)
        {
            return null;
        }
    }
}
