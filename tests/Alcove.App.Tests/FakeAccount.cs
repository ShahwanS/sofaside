using System.Net;
using System.Net.Http;
using Alcove.Core.Games;
using Alcove.Core.Stores;

namespace Alcove.App.Tests;

/// <summary>An account at a store that numbers its sessions and remembers what was exchanged for them.</summary>
internal sealed class FakeAccount : IStoreAccount
{
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(1);
    public bool RefusesRenewal { get; set; }
    public string? Rejected { get; set; }
    public TaskCompletionSource? Pause { get; set; }
    public List<string> Exchanged { get; } = [];

    public StoreId Store => StoreId.Gog;
    public string DisplayName => "GOG";
    public Uri SignInPage => new("https://example.test");

    public bool IsLastPage(Uri address) => false;

    public string? FindCode(Uri address, string pageText) => null;

    public Task<StoreSession> SignInAsync(string code, CancellationToken cancellation) => Create(code);

    public async Task<StoreSession> RenewAsync(StoreSession session, CancellationToken cancellation)
    {
        await (Pause?.Task ?? Task.CompletedTask);
        return RefusesRenewal ? throw new SignInRefusedException("no") : await Create(session.RefreshToken);
    }

    public Task<IReadOnlyList<FoundGame>> FindGamesAsync(StoreSession session, CancellationToken cancellation) =>
        session.AccessToken == Rejected
            ? throw new HttpRequestException("no", null, HttpStatusCode.Unauthorized)
            : Task.FromResult<IReadOnlyList<FoundGame>>([TestApp.Found("Fez")]);

    private Task<StoreSession> Create(string exchanged)
    {
        Exchanged.Add(exchanged);
        var number = Exchanged.Count;
        return Task.FromResult(new StoreSession(
            "42", "Sam", $"access-{number}", $"refresh-{number}", DateTimeOffset.Now + Lifetime));
    }
}
