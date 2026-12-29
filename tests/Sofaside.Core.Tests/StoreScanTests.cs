using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Core.Tests;

public class StoreScanTests
{
    [Fact]
    public void Owned_games_join_the_installed_ones_without_changing_what_is_installed()
    {
        var installed = new FoundGame { StoreGameId = "a", Name = "Control", IsInstalled = true, InstallFolder = "E:" };
        var scan = new StoreScan(StoreId.Epic, [installed]).WithOwned(
        [
            new FoundGame { StoreGameId = "A", Name = "Control", Played = TimeSpan.FromHours(3) },
            new FoundGame { StoreGameId = "b", Name = "Fez" },
        ]);

        Assert.Equal(installed with { Played = TimeSpan.FromHours(3) }, scan.Games[0]);
        Assert.Equal(["Control", "Fez"], scan.Games.Select(game => game.Name));
        Assert.False(scan.Games[1].IsInstalled);
    }
}
