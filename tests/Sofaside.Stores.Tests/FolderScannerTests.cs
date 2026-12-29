using Sofaside.Stores.Manual;

namespace Sofaside.Stores.Tests;

public sealed class FolderScannerTests : IDisposable
{
    private readonly TemporaryFolder _root = new();

    public void Dispose() => _root.Dispose();

    [Theory]
    [InlineData("RedDeadRedemption2", "Red Dead Redemption 2")]
    [InlineData("Devil-May-Cry-HD-Collection-AnkerGames_5", "Devil May Cry HD Collection")]
    [InlineData("Hades [FitGirl Repack]", "Hades")]
    [InlineData("Hollow Knight v1.5.78", "Hollow Knight")]
    [InlineData("DOOMEternal", "DOOM Eternal")]
    [InlineData("Marvel's Spider-Man 2", "Marvel's Spider-Man 2")]
    [InlineData("Clone Hero", "Clone Hero")]
    [InlineData("INSIDE", "INSIDE")]
    [InlineData("Mini Games 3", "Mini Games 3")]
    public void Turns_a_folder_name_into_a_title(string folder, string title) =>
        Assert.Equal(title, FolderTitle.Tidy(folder));

    [Fact]
    public void Picks_the_game_and_not_its_helpers()
    {
        _root.Write("Clone Hero/Clone Hero.exe");
        _root.Write("Clone Hero/unins000.exe", "much larger than the game");
        _root.Write("Clone Hero/UnityCrashHandler64.exe", "larger too");
        _root.Write("Clone Hero/_Redist/vc_redist.x64.exe", "larger too");
        _root.Write("Clone Hero/UnityPlayer.dll");

        var game = Assert.Single(Find());

        Assert.Equal("Clone Hero.exe", Path.GetFileName(game.Program));
        Assert.True(game.LooksLikeGame);
    }

    [Fact]
    public void Goes_past_a_folder_around_the_real_one()
    {
        _root.Write("Devil-May-Cry-AnkerGames/Devil May Cry/dmc1.exe", "large");
        _root.Write("Devil-May-Cry-AnkerGames/Devil May Cry/dmcLauncher.exe");

        var game = Assert.Single(Find());

        Assert.Equal("Devil May Cry", game.Name);
        Assert.Equal("dmcLauncher.exe", Path.GetFileName(game.Program));
        Assert.EndsWith("Devil May Cry", game.Folder);
    }

    [Fact]
    public void Finds_a_program_deep_inside_but_keeps_the_game_folder()
    {
        _root.Write("Little Game/Little/Binaries/Win64/Little-Win64-Shipping.exe");

        var game = Assert.Single(Find());

        Assert.Equal("Little Game", game.Name);
        Assert.True(game.LooksLikeGame);
    }

    [Fact]
    public void Leaves_out_installers_stores_and_games_that_are_already_there()
    {
        _root.Write("gta 6/setup.exe");
        _root.Write("Steam/steam.exe");
        _root.Write("Hades/Hades.exe");
        _root.Write("Hades 2/Hades2.exe");

        var found = Find(Path.Combine(_root.Path, "Hades"));

        Assert.Equal(["Hades 2"], found.Select(game => game.Name));
    }

    [Fact]
    public void Leaves_out_a_folder_around_a_known_game()
    {
        _root.Write("Collection/Hades/Hades.exe");

        Assert.Empty(Find(Path.Combine(_root.Path, "Collection", "Hades")));
    }

    [Fact]
    public void Is_unsure_about_programs_without_game_files()
    {
        _root.Write("RStudio/rstudio.exe");

        Assert.False(Assert.Single(Find()).LooksLikeGame);
    }

    [Fact]
    public void Takes_the_games_own_folder_as_well()
    {
        _root.Write("Hades/Hades.exe");
        _root.Write("Hades/steam_api64.dll");
        var folder = Path.Combine(_root.Path, "Hades");

        Assert.Equal("Hades", Assert.Single(FolderScanner.Find([folder], [], CancellationToken.None)).Name);
    }

    [Fact]
    public void Passes_over_a_folder_that_is_gone() =>
        Assert.Empty(FolderScanner.Find([Path.Combine(_root.Path, "gone")], [], CancellationToken.None));

    private IReadOnlyList<FolderGame> Find(params string[] known) =>
        FolderScanner.Find([_root.Path], known, CancellationToken.None);
}
