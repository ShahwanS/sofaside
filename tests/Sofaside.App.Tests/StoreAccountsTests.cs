using System.IO;
using Sofaside.App.Accounts;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;

namespace Sofaside.App.Tests;

public sealed class StoreAccountsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sofaside-accounts-").FullName;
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
    public async Task Two_questions_at_once_renew_only_once()
    {
        _store.Lifetime = TimeSpan.Zero;
        await Open().SignInAsync(_store, "code");
        _store.Lifetime = TimeSpan.FromHours(1);
        _store.Pause = new TaskCompletionSource();
        var accounts = Open();

        var games = accounts.FindGamesAsync(CancellationToken.None);
        var token = accounts.AskAsync(StoreId.Gog, session => Task.FromResult(session.AccessToken));
        _store.Pause.SetResult();

        Assert.Single(await games);
        Assert.Equal("access-2", await token);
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
}
