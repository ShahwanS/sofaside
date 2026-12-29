namespace Sofaside.Core.Stores;

/// <summary>What a store hands out after the user signed in there. Whoever has it can act as the user.</summary>
/// <param name="AccountId">The store's own identifier for the user.</param>
/// <param name="Name">The name the user has at the store.</param>
/// <param name="AccessToken">Goes along with every request. Works for a few hours.</param>
/// <param name="RefreshToken">Gets a new session when this one ends. Works once.</param>
/// <param name="ExpiresAt">When the access token stops working.</param>
public sealed record StoreSession(
    string AccountId,
    string Name,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt)
{
    /// <summary>Only the name, so the tokens can't end up in a log by accident.</summary>
    public override string ToString() => $"Session of {Name}";
}
