using Sofaside.Stores.Gog;
using Sofaside.Stores.Xbox;

namespace Sofaside.Stores.Tests;

public sealed class MicrosoftCatalogTests : IDisposable
{
    private const string Address = "https://displaycatalog.mp.microsoft.com/v7.0/products/lookup"
        + "?alternateId=PackageFamilyName&fieldsTemplate=Details&market=US&languages=en-US&Value=Some.Game_abc";

    private readonly TemporaryFolder _disk = new();

    public void Dispose() => _disk.Dispose();

    [Fact]
    public async Task Xbox_games_get_their_pictures_from_microsoft_and_it_is_asked_once()
    {
        var microsoft = new FakeStore().On(Address, """
            { "Products": [ { "LocalizedProperties": [ {
                "ProductDescription": "Blocks.", "DeveloperName": "Mojang", "PublisherName": "",
                "Images": [
                  { "ImagePurpose": "Logo", "Uri": "//e.test/logo" },
                  { "ImagePurpose": "Poster", "Uri": "//e.test/poster" } ] } ] } ] }
            """);
        using var http = new HttpClient(microsoft);
        var catalog = new MicrosoftCatalog(http, _disk.Path);

        for (var time = 0; time < 2; time++)
        {
            var found = await catalog.FindAsync("Some.Game_abc", CancellationToken.None);
            Assert.Equal("https://e.test/poster?w=720", found?.Artwork.Cover);
            Assert.Null(found?.Artwork.Background);
            Assert.Equal("Blocks.", found?.Details.Description);
            Assert.Equal(["Mojang"], found?.Details.Developers);
            Assert.Empty(found!.Details.Publishers);
        }

        Assert.Null(Assert.Single(microsoft.Asked).Token);
    }

    [Theory]
    [InlineData("LIMBO", "https://e.test/limbo?w=720")]
    [InlineData("Limbo 2", null)]
    public async Task Finds_a_game_from_anywhere_by_its_exact_name(string name, string? cover)
    {
        const string start = "https://displaycatalog.mp.microsoft.com/v7.0/";
        var microsoft = new FakeStore()
            .On(start + "productFamilies/autosuggest", """
                { "Results": [
                  { "Products": [ { "ProductId": "BOT", "Title": "Limbot" } ] },
                  { "Products": [ { "ProductId": "LIM", "Title": "Limbo™" } ] } ] }
                """)
            .On(start + "products?fieldsTemplate=Details&market=US&languages=en-US&bigIds=LIM", """
                { "Products": [ { "LocalizedProperties": [ {
                    "Images": [ { "ImagePurpose": "Poster", "Uri": "//e.test/limbo" } ] } ] } ] }
                """);
        using var http = new HttpClient(microsoft);

        var found = await new MicrosoftCatalog(http, _disk.Path).FindByNameAsync(name, CancellationToken.None);

        Assert.Equal(cover, found?.Artwork.Cover);
    }

    [Fact]
    public async Task Gog_is_asked_by_name_too_and_again_after_two_weeks()
    {
        var gog = new FakeStore().On("https://catalog.gog.com/v1/catalog", """
            { "products": [ { "title": "Hungry Lamb", "coverVertical": "https://e.test/lamb" },
              { "title": "Fez", "coverVertical": "https://e.test/fez" } ] }
            """);
        using var http = new HttpClient(gog);
        var catalog = new GogCatalog(http, _disk.Path);

        var found = await catalog.FindByNameAsync("FEZ", CancellationToken.None);
        Assert.Equal("https://e.test/fez", found?.Artwork.Cover);
        await catalog.FindByNameAsync("Fez", CancellationToken.None);
        Assert.Single(gog.Asked);

        File.SetLastWriteTimeUtc(Assert.Single(Directory.GetFiles(_disk.Path)), DateTime.UtcNow.AddDays(-15));
        await catalog.FindByNameAsync("Fez", CancellationToken.None);
        Assert.Equal(2, gog.Asked.Count);
    }

    [Fact]
    public async Task An_app_microsoft_does_not_know_has_no_description()
    {
        using var http = new HttpClient(new FakeStore().On(Address, """{ "Products": [] }"""));

        Assert.Null(await new MicrosoftCatalog(http, _disk.Path).FindAsync("Some.Game_abc", CancellationToken.None));
    }
}
