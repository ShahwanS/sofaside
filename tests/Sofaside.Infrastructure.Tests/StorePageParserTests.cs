using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Infrastructure.Metadata;

namespace Sofaside.Infrastructure.Tests;

public class StorePageParserTests
{
    [Fact]
    public void Reads_the_fields_sofaside_shows()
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
    public void Reads_trailers_that_can_be_played()
    {
        using var answer = JsonDocument.Parse("""
            { "movies": [
              { "name": "Launch", "thumbnail": "https://e.test/1.jpg", "hls_h264": "https://e.test/1.m3u8" },
              { "name": "No stream", "thumbnail": "https://example.test/2.jpg" },
              { "name": "Not encrypted", "thumbnail": "https://e.test/3.jpg", "hls_h264": "http://e.test/3.m3u8" }
            ] }
            """);

        Assert.Equal(
            [new Trailer("Launch", "https://e.test/1.jpg", "https://e.test/1.m3u8")],
            StorePageParser.Parse(answer.RootElement).Trailers);
    }

    [Fact]
    public void Copes_with_an_empty_page()
    {
        using var answer = JsonDocument.Parse("{}");

        Assert.Empty(StorePageParser.Parse(answer.RootElement).Screenshots);
    }
}
