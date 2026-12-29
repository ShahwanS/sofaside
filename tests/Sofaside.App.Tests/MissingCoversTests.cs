using System.IO;
using System.Windows.Media.Imaging;
using Sofaside.App.Editing;
using Sofaside.App.Pictures;
using Sofaside.Core.Games;

namespace Sofaside.App.Tests;

public sealed class MissingCoversTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_game_nobody_knows_gets_a_drawn_cover_once()
    {
        _app.Add(StoreId.Manual, TestApp.Found("My Own Game"));

        Assert.True(await FindAsync());
        Assert.False(await FindAsync());

        var game = _app.Find("My Own Game");
        Assert.Null(game.Artwork.Cover);
        using var file = File.OpenRead(ArtworkSources.Cover(game)[^1]!);
        var picture = BitmapFrame.Create(file);
        Assert.Equal((600, 900), (picture.PixelWidth, picture.PixelHeight));
    }

    [Fact]
    public async Task A_real_cover_goes_first_and_a_new_name_draws_again()
    {
        _app.Add(StoreId.Manual, TestApp.Found("Fezz"));
        await FindAsync();
        var drawn = _app.Find("Fezz").Artwork.Drawn;

        var edit = new EditGameViewModel(_app.Services, _app, _app.Find("Fezz")) { Name = "Fez" };
        edit.SaveCommand.Execute(null);
        await FindAsync();
        Assert.NotEqual(drawn, _app.Find("Fez").Artwork.Drawn);

        _app.Add(StoreId.Manual, TestApp.Found("Fezz") with { Artwork = new Artwork(Cover: "https://e.test/fez") });
        Assert.Equal("https://e.test/fez", ArtworkSources.Cover(_app.Find("Fez")).OfType<string>().First());
    }

    private Task<bool> FindAsync() => new MissingCovers(_app.Services).FindAsync(CancellationToken.None);
}
