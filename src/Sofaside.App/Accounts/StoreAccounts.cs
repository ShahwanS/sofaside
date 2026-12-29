using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;

namespace Sofaside.App.Accounts;

/// <summary>The games one account owns.</summary>
internal sealed record OwnedGames(StoreId Store, IReadOnlyList<FoundGame> Games);

/// <summary>
/// The stores the user signed in to. Keeps their sessions alive and asks them for games now and then.
/// Not thread safe: use it from the window's thread.
/// </summary>
internal sealed class StoreAccounts
{
    /// <summary>People don't buy games every minute.</summary>
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(1);

    /// <summary>A session is renewed a little early, so it doesn't end halfway through.</summary>
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);

    private readonly IReadOnlyList<IStoreAccount> _accounts;
    private readonly SignInKeys _keys;
    private readonly LogFile _log;
    private readonly Dictionary<StoreId, StoreSession> _sessions = [];
    private readonly Dictionary<StoreId, DateTimeOffset> _lastAsked = [];
    private readonly Dictionary<StoreId, AccountState> _problems = [];
    private readonly Dictionary<StoreId, Task<StoreSession>> _renewals = [];

    public StoreAccounts(IReadOnlyList<IStoreAccount> accounts, SignInKeys keys, LogFile log)
    {
        _accounts = accounts;
        _keys = keys;
        _log = log;
        foreach (var store in accounts.Select(account => account.Store))
        {
            if (keys.Load(store) is { } session)
            {
                _sessions[store] = session;
            }
        }
    }

    /// <summary>Null when Sofaside can't sign in to this store.</summary>
    public IStoreAccount? Find(StoreId store) => _accounts.FirstOrDefault(account => account.Store == store);

    public AccountStatus StatusOf(StoreId store) => _sessions.TryGetValue(store, out var session)
        ? new AccountStatus(_problems.GetValueOrDefault(store, AccountState.SignedIn), session.Name)
        : new AccountStatus(AccountState.SignedOut, null);

    /// <summary>The names of the stores that wait for a sign-in.</summary>
    public IReadOnlyList<string> SignedOut => _accounts
        .Where(account => StatusOf(account.Store).State is AccountState.SignedOut or AccountState.Ended)
        .Select(account => account.DisplayName)
        .ToList();

    /// <returns>True when the store accepted the code from its sign-in page.</returns>
    public async Task<bool> SignInAsync(IStoreAccount account, string code)
    {
        try
        {
            Keep(account.Store, await account.SignInAsync(code, CancellationToken.None));
            _lastAsked.Remove(account.Store);
            return true;
        }
        catch (Exception problem) when (problem is SignInRefusedException || IsTrouble(problem))
        {
            _log.Write($"Couldn't sign in to {account.DisplayName}", problem);
            return false;
        }
    }

    /// <summary>Forgets the session. Games that are already in the library stay.</summary>
    public void SignOut(StoreId store)
    {
        _sessions.Remove(store);
        _problems.Remove(store);
        try
        {
            _keys.Delete(store);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            _log.Write($"Couldn't delete the sign-in for {store}", problem);
        }
    }

    /// <summary>Asks the stores that weren't asked for a while. One that can't answer never stops the rest.</summary>
    public async Task<IReadOnlyList<OwnedGames>> FindGamesAsync(CancellationToken cancellation)
    {
        var due = _accounts.Where(account => _sessions.ContainsKey(account.Store) && IsDue(account.Store)).ToList();
        foreach (var account in due)
        {
            // Noted before asking. Otherwise a second refresh could renew the same session, which only works once.
            _lastAsked[account.Store] = DateTimeOffset.Now;
        }

        var answers = await Task.WhenAll(due.Select(account => FindGamesAsync(account, cancellation)));
        return answers.OfType<OwnedGames>().ToList();
    }

    /// <summary>Asks a store something on behalf of the user, with a session that still works.</summary>
    /// <exception cref="SignInRefusedException">The user has to sign in first.</exception>
    public async Task<T> AskAsync<T>(StoreId store, Func<StoreSession, Task<T>> ask)
    {
        if (Find(store) is not { } account || !_sessions.TryGetValue(store, out var session))
        {
            throw new SignInRefusedException("The user isn't signed in.");
        }

        if (session.ExpiresAt - DateTimeOffset.Now < RenewBefore)
        {
            session = await RenewAsync(account, session);
        }

        try
        {
            return await ask(session);
        }
        catch (HttpRequestException problem) when (problem.StatusCode == HttpStatusCode.Unauthorized)
        {
            return await ask(await RenewAsync(account, session));
        }
    }

    private static bool IsTrouble(Exception problem) => problem is HttpRequestException or JsonException
        or IOException or OperationCanceledException or InvalidOperationException or UnauthorizedAccessException;

    private bool IsDue(StoreId store) =>
        !_lastAsked.TryGetValue(store, out var asked) || DateTimeOffset.Now - asked > FreshFor;

    private async Task<OwnedGames?> FindGamesAsync(IStoreAccount account, CancellationToken cancellation)
    {
        var store = account.Store;
        var session = _sessions[store];
        try
        {
            var games = await AskAsync(store, current =>
            {
                session = current;
                return account.FindGamesAsync(current, cancellation);
            });
            if (!IsCurrent(store, session))
            {
                return null;
            }

            _problems.Remove(store);
            return new OwnedGames(store, games);
        }
        catch (Exception problem) when (problem is SignInRefusedException || IsTrouble(problem))
        {
            _log.Write($"Couldn't read the games from {account.DisplayName}", problem);
            if (IsCurrent(store, session))
            {
                _problems[store] =
                    problem is SignInRefusedException ? AccountState.Ended : AccountState.Unreachable;
                _lastAsked.Remove(store);
            }

            return null;
        }
    }

    /// <summary>A session can be renewed only once, so whoever comes second gets the same new one.</summary>
    private Task<StoreSession> RenewAsync(IStoreAccount account, StoreSession old)
    {
        if (_sessions.TryGetValue(account.Store, out var current) && current != old)
        {
            return Task.FromResult(current);
        }

        if (_renewals.TryGetValue(account.Store, out var running) && !running.IsCompleted)
        {
            return running;
        }

        return _renewals[account.Store] = RenewOnceAsync(account, old);
    }

    /// <summary>Can't be cancelled: the old session is gone, so the new one has to be kept.</summary>
    private async Task<StoreSession> RenewOnceAsync(IStoreAccount account, StoreSession old)
    {
        var renewed = await account.RenewAsync(old, CancellationToken.None);
        if (IsCurrent(account.Store, old))
        {
            Keep(account.Store, renewed);
        }

        return renewed;
    }

    /// <summary>False when the user signed out, or in with another account, while the store was answering.</summary>
    private bool IsCurrent(StoreId store, StoreSession session) =>
        _sessions.TryGetValue(store, out var current) && current == session;

    private void Keep(StoreId store, StoreSession session)
    {
        _sessions[store] = session;
        _problems.Remove(store);
        _keys.Save(store, session);
    }
}
