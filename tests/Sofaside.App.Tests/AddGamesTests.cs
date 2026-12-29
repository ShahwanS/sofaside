using System.IO;
using Sofaside.App.Adding;

namespace Sofaside.App.Tests;

public sealed class AddGamesTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly string _root = Directory.CreateTempSubdirectory("sofaside-games-").FullName;

    public AddGamesTests()
    {
        Write("RedDeadRedemption2", "RDR2.exe", "bink2w64.dll");
        Write("Tool", "tool.exe");
    }

    public void Dispose()
    {
        _app.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Adds_only_what_the_user_chose_under_the_name_they_gave()
    {
        var page = await OpenPageAsync();
        Assert.Equal([true, false], page.Games.Select(game => game.IsChosen));
        page.Games[0].Name = "RDR 2";

        await page.AddChosenCommand.ExecuteAsync(null);

        var game = Assert.Single(_app.Services.Library.Entries).Game;
        Assert.Equal("RDR 2", game.Name);
        Assert.Equal(Path.Combine(_root, "RedDeadRedemption2"), game.InstallFolder);
        Assert.Equal(["Tool"], page.Games.Select(row => row.Name));
    }

    [Fact]
    public async Task Tells_about_a_new_game_once()
    {
        await OpenPageAsync();
        Assert.False(await _app.Services.NewGames.RefreshAsync(CancellationToken.None));

        Write("Hades", "Hades.exe", "steam_api64.dll");

        Assert.True(await _app.Services.NewGames.RefreshAsync(CancellationToken.None));
        Assert.Equal(2, _app.Services.NewGames.Count);
    }

    [Fact]
    public async Task An_ignored_folder_stays_away_until_the_user_wants_it_back()
    {
        var page = await OpenPageAsync();
        page.Games[0].IgnoreCommand.Execute(null);
        _app.Restart();
        await _app.Services.NewGames.RefreshAsync(CancellationToken.None);
        page = new AddGamesViewModel(_app.Services, _app);
        Assert.Equal(["Tool"], page.Games.Select(game => game.Name));

        await page.ShowIgnoredCommand.ExecuteAsync(null);

        Assert.Equal(2, page.Games.Count);
    }

    [Fact]
    public async Task A_refresh_keeps_what_the_user_typed()
    {
        var page = await OpenPageAsync();
        page.Games[0].Name = "My name";

        await _app.Services.NewGames.RefreshAsync(CancellationToken.None);
        page.Refresh();

        Assert.Equal("My name", page.Games[0].Name);
    }

    [Fact]
    public async Task Removing_a_folder_takes_its_games_off_the_page()
    {
        var page = await OpenPageAsync();
        page.Folders[0].RemoveCommand.Execute(null);
        await page.AddFolderAsync(Path.Combine(_root, "nothing"));

        Assert.Empty(page.Games);
    }

    private async Task<AddGamesViewModel> OpenPageAsync()
    {
        var page = new AddGamesViewModel(_app.Services, _app);
        await page.AddFolderAsync(_root);
        return page;
    }

    private void Write(string folder, params string[] files)
    {
        Directory.CreateDirectory(Path.Combine(_root, folder));
        foreach (var file in files)
        {
            File.WriteAllText(Path.Combine(_root, folder, file), "");
        }
    }
}
