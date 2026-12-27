using System.Text.Json;
using Alcove.Infrastructure.Metadata;

namespace Alcove.Infrastructure.Tests;

public class StorePageParserTests
{
    [Fact]
    public void Reads_the_fields_alcove_shows()
    {
        using var answer = JsonDocument.Parse("""
            { "short_description": "Defy the god &amp; win", "about_the_game": "<p>Hi</p>",
              "metacritic": { "score": 93 }, "release_date": { "date": "Sep 17, 2020" },
              "screenshots": [{ "path_full": "https://example.test/1.jpg" }, { "id": 2 }],
              "developers": ["Supergiant Games"], "genres": [{ "id": "1", "description": "Action" }] }
            """);

        var page = StorePageParser.Parse(answer.RootElement);

        Assert.Equal("Defy the god & win", page.Summary);
        Assert.Equal(["https://example.test/1.jpg"], page.Screenshots);
        Assert.Equal(93, page.Details.CriticScore);
        Assert.Equal(new DateOnly(2020, 9, 17), page.Details.Released);
        Assert.Equal(["Action"], page.Details.Genres);
    }

    [Fact]
    public void Copes_with_an_empty_page()
    {
        using var answer = JsonDocument.Parse("{}");

        Assert.Empty(StorePageParser.Parse(answer.RootElement).Screenshots);
    }
}
