using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

/// <summary>The page a store ends its sign-in with. Sofaside reads no other.</summary>
/// <param name="Address">Where it is.</param>
/// <param name="Text">What it says.</param>
/// <param name="Cookie">The one the store asked for, if it is there.</param>
public sealed record LastSignInPage(Uri Address, string Text, string? Cookie = null);

/// <summary>A cookie that takes the place of a code.</summary>
public sealed record SignInCookie(Uri Address, string Name);

/// <summary>
/// The user's account at a store. The user signs in on the store's own page, so Sofaside never sees the password.
/// That page ends with a code that works once, which is exchanged for a session.
/// </summary>
public interface IStoreAccount
{
    StoreId Store { get; }

    string DisplayName { get; }

    Uri SignInPage { get; }

    /// <summary>True for the page that carries the code. No other page may be read.</summary>
    bool IsLastPage(Uri address);

    /// <summary>For a store without codes: the one cookie that says who signed in.</summary>
    SignInCookie? Cookie => null;

    /// <summary>The code from the last page, or null when there is none.</summary>
    string? FindCode(LastSignInPage page);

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
