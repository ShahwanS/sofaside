using Sofaside.App.Playing;
using Sofaside.Core.Discovery;
using Sofaside.Core.Games;

namespace Sofaside.App.Home;

/// <summary>A game the user would like to have. It opens in the store, because it has no page here yet.</summary>
internal sealed class WishCardViewModel(Wish wish, GameLauncher launcher, INavigator navigator) : CardViewModel
{
    public override string Name => wish.Name;

    public override string Note => (wish.Price, wish.Discount) switch
    {
        (null, _) => "",
        (var price, > 0) => $"{price}, {wish.Discount}% off",
        (var price, _) => price,
    };

    public override IReadOnlyList<string?> Cover { get; } = [wish.Cover];

    public override object Look => wish;

    protected override void Open()
    {
        if (!launcher.TryOpen(LaunchTarget.Link("steam://store/", wish.StoreGameId)))
        {
            navigator.Say("Couldn't open Steam. Check that it's installed.");
        }
    }
}
