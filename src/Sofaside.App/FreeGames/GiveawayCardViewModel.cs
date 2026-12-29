using Sofaside.App.Playing;
using Sofaside.Core.Stores;

namespace Sofaside.App.FreeGames;

/// <summary>A game to claim. It opens in the store, because claiming needs the user's account there.</summary>
internal sealed class GiveawayCardViewModel(
    Giveaway giveaway, string note, bool isOwned, GameLauncher launcher, INavigator navigator) : CardViewModel
{
    public override string Name => giveaway.Name;

    public override string Note => note;

    /// <summary>The list of other shops only has banners.</summary>
    public override bool IsWide => giveaway.Shop is not null;

    public override bool IsDimmed => isOwned;

    public override IReadOnlyList<string?> Cover { get; } = [giveaway.Cover];

    public override object Look => (giveaway, note, isOwned);

    protected override void Open()
    {
        if (!launcher.TryOpen(giveaway.Page))
        {
            navigator.Say($"Couldn't open {giveaway.Shop ?? launcher.StoreName(giveaway.Store)}.");
        }
    }
}
