using System.IO;
using System.Net;
using System.Net.Http;
using Alcove.App.Accounts;
using Alcove.Core.Games;
using Alcove.Core.Stores;
using Alcove.Infrastructure;

namespace Alcove.App.Tests;

public sealed class StoreAccountsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("alcove-accounts-").FullName;
    private readonly FakeAccount _store = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Stays_signed_in_after_a_restart_and_asks_only_now_and_then()
    {
        await Open().SignInAsync(_store, "code");
        var accounts = Open();

        var first = await accounts.FindGamesAsync(CancellationToken.None);
        var second = await accounts.FindGamesAsync(CancellationToken.None);

        Assert.Equal(new AccountStatus(AccountState.SignedIn, "Sam"), accounts.StatusOf(StoreId.Gog));
        Assert.Single(Assert.Single(first).Games);
        Assert.Empty(second);
    }

    [Fact]
    public async Task Renews_an_old_session_and_keeps_the_new_one()
    {
        _store.Lifetime = TimeSpan.Zero;
        await Open().SignInAsync(_store, "code");
        _store.Lifetime = TimeSpan.FromHours(1);

        await Open().FindGamesAsync(CancellationToken.None);
        await Open().FindGamesAsync(CancellationToken.None);

        Assert.Equal(["code", "refresh-1"], _store.Exchanged);
    }

    [Fact]
    public async Task Renews_a_session_the_store_ended_early()
    {
        var accounts = Open();
        await accounts.SignInAsync(_store, "code");
        _store.Rejected = "access-1";

        Assert.Single(await accounts.FindGamesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Overlapping_refreshes_renew_only_once()
    {
        _store.Lifetime = TimeSpan.Zero;
        await Open().SignInAsync(_store, "code");
        var accounts = Open();

        await Task.WhenAll(
            accounts.FindGamesAsync(CancellationToken.None), accounts.FindGamesAsync(CancellationToken.None));

        Assert.Equal(["code", "refresh-1"], _store.Exchanged);
    }

    [Fact]
    public async Task Asks_the_user_to_sign_in_again_when_the_store_refuses()
    {
        _store.Lifetime = TimeSpan.Zero;
        var accounts = Open();
        await accounts.SignInAsync(_store, "code");
        _store.RefusesRenewal = true;

        Assert.Empty(await accounts.FindGamesAsync(CancellationToken.None));
        Assert.Equal(AccountState.Ended, accounts.StatusOf(StoreId.Gog).State);
    }

    [Fact]
    public async Task Signing_out_wins_from_an_answer_that_is_still_on_its_way()
    {
        _store.Lifetime = TimeSpan.Zero;
        var accounts = Open();
        await accounts.SignInAsync(_store, "code");
        _store.Pause = new TaskCompletionSource();

        var asking = accounts.FindGamesAsync(CancellationToken.None);
        accounts.SignOut(StoreId.Gog);
        _store.Pause.SetResult();

        Assert.Empty(await asking);
        Assert.Equal(AccountState.SignedOut, Open().StatusOf(StoreId.Gog).State);
    }

    private StoreAccounts Open()
    {
        var log = new LogFile(Path.Combine(_folder, "test.log"));
        return new StoreAccounts([_store], new SignInKeys(_folder, log), log);
    }

    private sealed class FakeAccount : IStoreAccount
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
}
