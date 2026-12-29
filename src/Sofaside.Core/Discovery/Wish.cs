namespace Sofaside.Core.Discovery;

/// <summary>A game on the user's wishlist.</summary>
/// <param name="StoreGameId">The store's own identifier.</param>
/// <param name="Name">The game's name.</param>
/// <param name="Cover">Address of its cover, if it has one.</param>
/// <param name="Price">As the store writes it, or null when it can't be bought yet.</param>
/// <param name="Discount">Percent off right now.</param>
public sealed record Wish(string StoreGameId, string Name, string? Cover, string? Price, int Discount);
