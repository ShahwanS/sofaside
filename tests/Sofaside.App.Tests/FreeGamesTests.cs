using System.Net.Http;
using Sofaside.App.FreeGames;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.App.Tests;

public sealed class FreeGamesTests : IDisposable
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Now;
    private readonly TestApp _app = new();
    private readonly FakeGiveaways _epic = new(StoreId.Epic, "Epic Games");
    private readonly FakeGiveaways _gog = new(StoreId.Gog, "GOG");

    public FreeGamesTests() => _app.Services.ChangeSettings(settings => settings with { LookUpGamesOnline = true });

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Shows_what_is_free_now_and_next_and_which_stores_have_nothing()
    {
        _app.Add(StoreId.Epic, TestApp.Found("Owned"));
        _epic.Games =
        [
            Free("Owned", until: Now.AddDays(1)),
            Free("Over", until: Now.AddMinutes(-1)),
            Free("New", until: Now.AddDays(1)),
            Free("Later", from: Now.AddDays(1)),
        ];

        var page = await OpenAsync(Finder());

        Assert.Equal(["Epic Games", "Coming next"], page.Groups.Select(group => group.Title));
        Assert.Equal(["Owned", "New"], page.Groups[0].Games.Select(card => card.Name));
        Assert.Equal("In your library", page.Groups[0].Games[0].Note);
        Assert.StartsWith("Until tomorrow", page.Groups[0].Games[1].Note, StringComparison.Ordinal);
        Assert.StartsWith("From tomorrow", page.Groups[1].Games.Single().Note, StringComparison.Ordinal);
        Assert.Equal("Nothing to claim right now at GOG.", page.Message);
    }

    [Fact]
    public async Task A_store_that_cant_be_reached_is_named_and_asked_again()
    {
        _epic.Games = [Free("New")];
        _gog.Problem = new HttpRequestException("No internet");
        var finder = Finder();

        Assert.Equal("Couldn't reach GOG.", (await OpenAsync(finder)).Message);
        _gog.Problem = null;
        Assert.Equal("Nothing to claim right now at GOG.", (await OpenAsync(finder)).Message);
        await OpenAsync(finder);

        Assert.Equal(2, _gog.TimesAsked);
    }

    [Fact]
    public async Task A_list_of_other_shops_repeats_nothing_and_says_where()
    {
        _epic.Games = [Free("Fez")];
        _gog.Games = [Free("FEZ"), Free("Moth", until: Now.AddDays(1)) with { Shop = "itch.io" }];

        var page = await OpenAsync(Finder());

        var card = Assert.Single(page.Groups[1].Games);
        Assert.StartsWith("itch.io, until tomorrow", card.Note, StringComparison.Ordinal);
        Assert.True(card.IsWide);
        Assert.False(page.Groups[0].Games.Single().IsWide);
    }

    [Fact]
    public async Task Asks_nobody_when_looking_things_up_is_switched_off()
    {
        _app.Services.ChangeSettings(settings => settings with { LookUpGamesOnline = false });

        var page = await OpenAsync(Finder());

        Assert.Empty(page.Groups);
        Assert.Contains("Settings", page.Message, StringComparison.Ordinal);
        Assert.Equal(0, _epic.TimesAsked);
    }

    private static Giveaway Free(string name, DateTimeOffset? from = null, DateTimeOffset? until = null) =>
        new(StoreId.Epic, name, null, new LaunchTarget("https://example.test"), from, until);

    private GiveawayFinder Finder() => new([_epic, _gog], _app.Services.Log);

    private async Task<FreeGamesViewModel> OpenAsync(GiveawayFinder finder)
    {
        var page = new FreeGamesViewModel(_app.Services, _app, finder);
        await page.Loading;
        return page;
    }

    private sealed class FakeGiveaways(StoreId store, string name) : IGiveaways
    {
        public StoreId Store => store;

        public string DisplayName => name;

        public IReadOnlyList<Giveaway> Games { get; set; } = [];

        public Exception? Problem { get; set; }

        public int TimesAsked { get; private set; }

        public Task<IReadOnlyList<Giveaway>> FindAsync(string country, CancellationToken cancellation)
        {
            TimesAsked++;
            return Problem is null
                ? Task.FromResult(Games)
                : Task.FromException<IReadOnlyList<Giveaway>>(Problem);
        }
    }
}
