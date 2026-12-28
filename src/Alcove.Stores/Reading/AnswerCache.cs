using System.Text.Json;

namespace Alcove.Stores.Reading;

/// <summary>Keeps what a store said about each game, so it is only asked once. Holds nothing personal.</summary>
internal sealed class AnswerCache(string folder)
{
    public async Task<JsonElement?> GetAsync(string id, Func<Task<JsonElement?>> ask)
    {
        // The id becomes a file name, and it comes from outside.
        if (id.Length == 0 || !id.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            return await ask().ConfigureAwait(false);
        }

        var path = Path.Combine(folder, id + ".json");
        if (Load(path) is { } saved)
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
