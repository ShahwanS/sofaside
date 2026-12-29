using System.Net;
using Sofaside.Core.Games;
using Sofaside.Infrastructure.Metadata;

namespace Sofaside.Infrastructure.Tests;

public sealed class StorePagesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly Game _game =
        new() { Id = Guid.NewGuid(), Store = StoreId.Steam, StoreGameId = "7", Name = "Biped" };

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task A_page_from_before_trailers_is_read_again_but_kept_without_a_connection()
    {
        using var broken = new HttpClient(new FakeSteam(null));
        using var working = new HttpClient(new FakeSteam("""{ "7": { "success": true, "data": {} } }"""));
        await File.WriteAllTextAsync(
            _folder.File($"{_game.Id}.json"),
            $$"""{ "SteamAppId": 7, "FetchedAt": "{{DateTimeOffset.Now:O}}", "Summary": "Old" }""");

        var offline = await Open(broken).GetAsync(_game, CancellationToken.None);
        var online = await Open(working).GetAsync(_game, CancellationToken.None);
        var saved = await Open(broken).GetAsync(_game, CancellationToken.None);

        Assert.Equal("Old", offline?.Summary);
        Assert.Null(online?.Summary);
        Assert.Empty(saved!.Trailers!);
    }

    private StorePages Open(HttpClient http) =>
        new(Path.GetDirectoryName(_folder.File("x"))!, http, new LogFile(_folder.File("test.log")));

    private sealed class FakeSteam(string? answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            answer is null
                ? throw new HttpRequestException("No connection")
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) });
    }
}
