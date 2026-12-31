using Sofaside.Core.Games;
using Sofaside.Infrastructure.Metadata;

namespace Sofaside.Infrastructure.Tests;

public class CriticReviewsTests
{
    [Fact]
    public void Names_each_critic_once_and_leaves_out_consoles_shares_and_players()
    {
        var answer = $$"""
            { "results": { "bindings": [
              {{Score("Q207708", "8.6/10")}},
              {{Score("Q21039459", "66%")}},
              {{Score("Q21039459", "75/100", date: "2024-01-01")}},
              {{Score("Q21039459", "76/100", date: "2025-06-26")}},
              {{Score("Q150248", "61/100", platform: "Q13361286")}},
              {{Score("Q150248", "80/100")}},
              {{Score("Q150248", "86/100", platform: "Q1406")}},
              {{Score("Q37312", "9/10")}} ] } }
            """;

        Assert.Equal(
            [
                new Review("Metacritic", "86/100", IsAverage: true),
                new Review("OpenCritic", "76/100", IsAverage: true),
                new Review("IGN", "8.6/10", IsAverage: false),
            ],
            CriticReviews.Parse(answer));
    }

    [Fact]
    public void Reads_the_numbers_of_a_developers_games()
    {
        const string answer = """
            { "desc": "", "items": [
              { "name": "Hades II", "logo": "https://example.test/steam/apps/1145350/abc/capsule.jpg?t=1" },
              { "name": "A bundle", "logo": "https://example.test/steam/bundles/7/capsule.jpg" },
              { "name": "Pyre", "logo": "https://example.test/steam/apps/462770/capsule.jpg" }] }
            """;

        Assert.Equal([1145350, 462770], SteamDevelopers.ParseIds(answer));
    }

    private static string Score(string critic, string score, string? platform = null, string? date = null)
    {
        var fields = new List<string> { Field("by", Entity(critic)), Field("score", score) };
        if (platform is not null)
        {
            fields.Add(Field("platform", Entity(platform)));
        }

        if (date is not null)
        {
            fields.Add(Field("date", date));
        }

        return "{" + string.Join(",", fields) + "}";
    }

    private static string Entity(string id) => "http://www.wikidata.org/entity/" + id;

    private static string Field(string name, string value) => $$"""
        "{{name}}": { "type": "literal", "value": "{{value}}" }
        """;
}
