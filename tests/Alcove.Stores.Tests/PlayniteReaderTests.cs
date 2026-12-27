using Alcove.Core.Games;
using Alcove.Stores.PlayniteImport;

namespace Alcove.Stores.Tests;

public sealed class PlayniteReaderTests : IDisposable
{
    private const string Hades = "0a60878b-ee02-4975-824b-1b1ebfdb51ee";
    private const string Own = "f22018b1-6f1f-43fa-9d29-f1ae6188c229";
    private readonly TemporaryFolder _folder = new();

    public PlayniteReaderTests() => _folder.Write("library.json", $$"""
        { "games": [
          { "id": "{{Hades}}", "name": "Hades", "library": "Steam", "gameId": "1145360", "installed": true,
            "playtime": 3600, "last": "2026-12-01T10:00:00.0000000+01:00", "released": "2020-09-17",
            "genres": ["RPG"] },
          { "id": "{{Own}}", "name": "Mine", "library": "Playnite", "gameId": "x", "installed": true,
            "run": { "path": "F:\\Mine\\mine.exe", "dir": "F:\\Mine", "url": false } },
          { "id": "26998e39-3b90-4a91-91de-1a541d952930", "name": "Unknown store", "library": "Itch" }] }
        """);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Brings_games_over_with_the_ids_their_order_refers_to()
    {
        var scans = new PlayniteReader(_folder.Path).Read().Scans;

        var game = scans.Single(scan => scan.Store == StoreId.Steam).Games.Single();
        Assert.Equal(Guid.Parse(Hades), game.Id);
        Assert.Equal(new DateOnly(2020, 9, 17), game.Details.Released);
        Assert.Equal(TimeSpan.FromHours(1), game.Played);
        Assert.Equal(2, scans.Count);
        Assert.All(scans, scan => Assert.False(scan.ListsAllInstalled));
    }

    [Fact]
    public void Keeps_how_a_hand_added_game_starts()
    {
        var manual = new PlayniteReader(_folder.Path).Read().Scans.Single(scan => scan.Store == StoreId.Manual);

        Assert.Equal(new LaunchTarget(@"F:\Mine\mine.exe", null, @"F:\Mine"), manual.Games.Single().Launch);
    }

    [Fact]
    public void Brings_over_the_order_and_the_hours_the_first_shelf_counted()
    {
        _folder.Write("state.json", $$"""
            { "Platforms": ["Playnite", "Steam"], "Order": { "Steam": ["{{Hades}}"] },
              "Hours": { "{{Hades}}": { "Base": 3600, "Own": 1800, "Seen": 3600 } } }
            """);

        var library = new PlayniteReader(_folder.Path).Read();

        Assert.Equal([StoreId.Manual, StoreId.Steam], library.StoreOrder);
        Assert.Equal([Guid.Parse(Hades)], library.GameOrder[StoreId.Steam]);
        Assert.Equal(TimeSpan.FromMinutes(90), library.Scans.Single(s => s.Store == StoreId.Steam).Games[0].Played);
    }
}
