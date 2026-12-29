namespace Sofaside.App.Accounts;

internal enum AccountState
{
    SignedOut,
    SignedIn,

    /// <summary>The store ended the session, so the user has to sign in again.</summary>
    Ended,

    /// <summary>Signed in, but the last try to read the games failed.</summary>
    Unreachable,
}

/// <param name="State">How things stand between Sofaside and the store.</param>
/// <param name="UserName">The user's name there, or null when signed out.</param>
internal sealed record AccountStatus(AccountState State, string? UserName);
