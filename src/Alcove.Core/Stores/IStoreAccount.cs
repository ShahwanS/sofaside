using Alcove.Core.Games;

namespace Alcove.Core.Stores;

/// <summary>
/// The user's account at a store. The user signs in on the store's own page, so Alcove never sees the password.
/// That page ends with a code that works once, which is exchanged for a session.
/// </summary>
public interface IStoreAccount
{
    StoreId Store { get; }

    string DisplayName { get; }

    Uri SignInPage { get; }

    /// <summary>True for the page that carries the code. No other page may be read.</summary>
    bool IsLastPage(Uri address);

    /// <summary>The code from the last page, or null when there is none.</summary>
    string? FindCode(Uri address, string pageText);

    /// <summary>Exchanges the code. Throws <see cref="SignInRefusedException"/> when the store says no.</summary>
    Task<StoreSession> SignInAsync(string code, CancellationToken cancellation);

    /// <summary>
    /// Gets a new session. The old one can't be renewed again after this. Throws
    /// <see cref="SignInRefusedException"/> when the user has to sign in again.
    /// </summary>
    Task<StoreSession> RenewAsync(StoreSession session, CancellationToken cancellation);

    /// <summary>Every game the user owns there. Says nothing about what is installed.</summary>
    Task<IReadOnlyList<FoundGame>> FindGamesAsync(StoreSession session, CancellationToken cancellation);
}
