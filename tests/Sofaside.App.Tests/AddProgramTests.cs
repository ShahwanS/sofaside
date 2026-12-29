using System.IO;
using Sofaside.App.Adding;
using Sofaside.Core.Games;
using Sofaside.Infrastructure.Processes;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Tests;

public sealed class AddProgramTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("sofaside-add-");

    public void Dispose()
    {
        _app.Dispose();
        _folder.Delete(recursive: true);
    }

    [Fact]
    public async Task A_shortcut_keeps_its_name_and_its_options()
    {
        var program = Path.Combine(_folder.FullName, "client.exe");
        await File.WriteAllTextAsync(program, "");
        var shortcut = Path.Combine(_folder.FullName, "Teamfight Tactics.lnk");
        Shortcut.Write(shortcut, new LaunchTarget(program, "--product=tft"), "");

        await new AddGamesViewModel(_app.Services, _app).AddProgramAsync(shortcut);

        var game = _app.Find("Teamfight Tactics");
        Assert.Equal(new LaunchTarget(program, "--product=tft", _folder.FullName), game.Launch);
        Assert.Equal("Added Teamfight Tactics.", _app.Messages[^1]);
    }

    [Fact]
    public async Task Adding_a_removed_game_again_brings_it_back_with_its_new_name()
    {
        var program = Path.Combine(_folder.FullName, "client.exe");
        await File.WriteAllTextAsync(program, "");
        var page = new AddGamesViewModel(_app.Services, _app);
        await page.AddProgramAsync(program);
        var old = _app.Services.Library.Entries.Single().Game;
        _app.RemoveGame(old.Id);
        var shortcut = Path.Combine(_folder.FullName, "Rampa.lnk");
        Shortcut.Write(shortcut, new LaunchTarget(program), "");

        await page.AddProgramAsync(shortcut);

        Assert.Equal(old.Id, _app.Find("Rampa").Id);
    }

    [Fact]
    public async Task A_shortcut_to_nothing_says_so()
    {
        var broken = Path.Combine(_folder.FullName, "Broken.lnk");
        await File.WriteAllTextAsync(broken, "not a shortcut");

        await new AddGamesViewModel(_app.Services, _app).AddProgramAsync(broken);

        Assert.Empty(_app.Services.Library.Entries);
        Assert.StartsWith("This shortcut doesn't start a program", _app.Messages[^1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Desktop", @"C:\Users\sam\OneDrive\Desktop\rampa.exe", "rampa")]
    [InlineData("My Rampa", @"C:\Users\sam\OneDrive\Desktop\rampa.exe", null)]
    [InlineData("Hollow Knight", @"E:\Games\Hollow Knight\hk.exe", null)]
    public void Corrects_only_names_that_came_from_the_desktop(string name, string program, string? correct)
    {
        var game = new Game
        {
            Id = Guid.NewGuid(),
            Store = StoreId.Manual,
            StoreGameId = program,
            Name = name,
            Launch = new LaunchTarget(program),
        };

        Assert.Equal(correct, ManualStore.CorrectName(game));
    }

    [Theory]
    [InlineData(@"C:\Users\sam\OneDrive\Desktop\rampa.exe", "rampa", null)]
    [InlineData(@"C:\Users\sam\Desktop\TinyGame_v1.2.exe", "Tiny Game", null)]
    [InlineData(@"E:\Games\Hollow Knight\hk.exe", "Hollow Knight", @"E:\Games\Hollow Knight")]
    public void A_program_on_the_desktop_isnt_named_after_the_desktop(string path, string name, string? folder)
    {
        var game = ManualStore.FromProgram(path);

        Assert.Equal((name, folder), (game.Name, game.InstallFolder));
    }
}
