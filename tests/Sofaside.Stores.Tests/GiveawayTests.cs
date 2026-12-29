using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Steam;

namespace Sofaside.Stores.Tests;

public sealed class GiveawayTests : IDisposable
{
    private const string EpicList = "https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions";
    private const string GogCatalogue = "https://catalog.gog.com/v1/catalog?";
    private const string GogHome = "https://sections.gog.com/v1/pages/2f";

    private readonly FakeStore _store = new();
    private readonly HttpClient _http;

    public GiveawayTests() => _http = new HttpClient(_store);

    public void Dispose() => _http.Dispose();

    [Fact]
    public async Task Epic_lists_free_games_now_and_next_but_no_discounts()
    {
        _store.On(EpicList, $$"""
            { "data": { "Catalog": { "searchStore": { "elements": [
              { "title": "Alien", "productSlug": "alien/home",
                "keyImages": [ { "type": "Thumbnail", "url": "small" }, { "type": "OfferImageTall", "url": "tall" } ],
                "promotions": { "promotionalOffers": [ {{Offer("2026-12-28", "2026-12-29", 0)}} ],
                                "upcomingPromotionalOffers": [] } },
              { "title": "Mystery", "productSlug": "[]", "catalogNs": { "mappings": null },
                "promotions": { "promotionalOffers": [],
                                "upcomingPromotionalOffers": [ {{Offer("2026-12-29", "2026-12-30", 0)}} ] } },
              { "title": "Only cheaper", "productSlug": "cheaper",
                "promotions": { "promotionalOffers": [ {{Offer("2026-12-28", "2026-12-29", 40)}} ],
                                "upcomingPromotionalOffers": [] } },
              { "title": "Always free", "productSlug": "always", "promotions": null }
            ] } } } }
            """);

        var games = await new EpicGiveaways(_http).FindAsync("PT", CancellationToken.None);

        Assert.Equal(["Alien", "Mystery"], games.Select(game => game.Name));
        Assert.Equal("tall", games[0].Cover);
        Assert.Equal("https://store.epicgames.com/en-US/p/alien", games[0].Page.Path);
        Assert.Equal("https://store.epicgames.com/en-US/free-games", games[1].Page.Path);
        var noon = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
        Assert.True(games[0].HasStarted(noon));
        Assert.False(games[0].IsOver(noon));
        Assert.True(games[0].IsOver(noon.AddDays(1)));
        Assert.False(games[1].HasStarted(noon));
        Assert.Contains("country=PT", _store.Asked.Single().Address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Steam_lists_only_games_with_everything_off()
    {
        static string Row(int id, string title, int discount) =>
            $"<a data-ds-appid=\"{id}\"><span class=\"title\">{title}</span>"
            + $"<div data-discount=\"{discount}\"></div></a>";
        var answer = new { results_html = Row(10, "Cheap", 80) + Row(20, "Tom &amp; Co", 100) };
        _store.On("https://store.steampowered.com/search/results/?", JsonSerializer.Serialize(answer));

        var game = Assert.Single(await new SteamGiveaways(_http).FindAsync("PT", CancellationToken.None));

        Assert.Equal("Tom & Co", game.Name);
        Assert.Equal(LaunchTarget.Link("steam://store/", "20"), game.Page);
    }

    [Fact]
    public async Task Gog_joins_its_home_page_with_its_catalogue()
    {
        _store
            .On(GogCatalogue, """
                { "products": [ { "title": "Game A", "slug": "game_a", "coverVertical": "a" },
                                { "title": "Game B", "slug": "game_b", "coverVertical": "b" } ] }
                """)
            .On(GogHome + "/sections/7", """
                { "properties": { "endDate": "2026-12-30T10:00:00Z", "product": { "title": "Game A" } } }
                """)
            .On(GogHome + "?", """
                { "sections": [ { "sectionId": "6", "sectionType": "NEWS_SECTION" },
                                { "sectionId": "7", "sectionType": "GIVEAWAY_SECTION" } ] }
                """);

        var games = await new GogGiveaways(_http).FindAsync("PT", CancellationToken.None);

        Assert.Equal(["Game A", "Game B"], games.Select(game => game.Name));
        Assert.NotNull(games[0].Until);
        Assert.Equal("https://www.gog.com/en/game/game_b", games[1].Page.Path);
    }

    [Fact]
    public async Task A_gog_giveaway_that_looks_different_still_leads_to_gog()
    {
        _store
            .On(GogCatalogue, """{ "products": [] }""")
            .On(GogHome + "/sections/7", """{ "something": "else" }""")
            .On(GogHome + "?", """{ "sections": [ { "sectionId": "7", "sectionType": "GIVEAWAY_SECTION" } ] }""");

        var game = Assert.Single(await new GogGiveaways(_http).FindAsync("PT", CancellationToken.None));

        Assert.Equal("A free game on GOG", game.Name);
        Assert.Equal("https://www.gog.com/en", game.Page.Path);
    }

    [Fact]
    public async Task The_list_of_other_shops_starts_with_what_most_people_claimed()
    {
        _store.On("https://www.gamerpower.com/api/giveaways", """
            [ { "title": "Moth (Itchio) Giveaway", "platforms": "PC, Itch.io", "users": 5,
                "end_date": "2026-12-31 23:59:00", "open_giveaway_url": "https://www.gamerpower.com/open/moth" },
              { "title": "Realms (Steam) Key Giveaway", "platforms": "PC, Steam", "users": 90,
                "end_date": "N/A", "open_giveaway_url": "https://www.gamerpower.com/open/realms" },
              { "title": "Alien (Epic Games) Giveaway", "platforms": "PC, Epic Games Store", "users": 99,
                "open_giveaway_url": "https://www.gamerpower.com/open/alien" },
              { "title": "Odd (Stove) Giveaway", "platforms": "PC", "users": 99,
                "open_giveaway_url": "https://example.test/odd" } ]
            """);

        var games = await new GiveawayList(_http).FindAsync("PT", CancellationToken.None);

        Assert.Equal(["Realms", "Moth"], games.Select(game => game.Name));
        Assert.Equal(["Steam", "itch.io"], games.Select(game => game.Shop));
        Assert.Null(games[0].Until);
        Assert.Equal(31, games[1].Until?.Day);
    }

    private static string Offer(string from, string until, int percentLeft) => $$"""
        { "promotionalOffers": [ { "startDate": "{{from}}T00:00:00Z", "endDate": "{{until}}T00:00:00Z",
          "discountSetting": { "discountPercentage": {{percentLeft}} } } ] }
        """;
}
