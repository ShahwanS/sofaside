using Sofaside.Stores.Manual;
using static Sofaside.Stores.Tests.StoreSamples;

namespace Sofaside.Stores.Tests;

/// <summary>Runs next to the tests' own program, because the usual temporary folder is passed over.</summary>
public sealed class InstalledGamesTests : IDisposable
{
    private readonly TemporaryFolder _disk = new(AppContext.BaseDirectory);

    public void Dispose() => _disk.Dispose();

    [Fact]
    public void Finds_games_among_the_programs_windows_lists()
    {
        _disk.Write("Clone/Clone Hero.exe");
        _disk.Write("Clone/UnityPlayer.dll");
        _disk.Write("Notes/notes.exe");
        _disk.Write("Shop/shop.exe");
        _disk.Write("Shop/steam_api64.dll");

        var found = InstalledGames.Find(
            [
                Program("Clone Hero version v1.0.0", "Clone"),
                Program("Notes", "Notes"),
                Program("Some Launcher", "Shop"),
                Program("Gone", "Gone"),
            ],
            [],
            CancellationToken.None);

        var game = Assert.Single(found);
        Assert.Equal(("Clone Hero", Path.Combine(_disk.Path, "Clone")), (game.Name, game.Folder));
    }

    [Fact]
    public void Passes_over_games_that_are_known_already()
    {
        _disk.Write("Clone/game.exe");
        _disk.Write("Clone/UnityPlayer.dll");

        Assert.Empty(InstalledGames.Find(
            [Program("Clone Hero", "Clone")], [Path.Combine(_disk.Path, "Clone", "bin")], CancellationToken.None));
    }

    private Reading.RegistryRecord Program(string title, string folder) => Record(
        title, ("DisplayName", title), ("InstallLocation", Path.Combine(_disk.Path, folder) + "\\"));
}
