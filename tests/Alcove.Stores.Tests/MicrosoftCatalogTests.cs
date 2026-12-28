using Alcove.Stores.Xbox;

namespace Alcove.Stores.Tests;

public sealed class MicrosoftCatalogTests : IDisposable
{
    private const string Address = "https://displaycatalog.mp.microsoft.com/v7.0/products/lookup"
        + "?alternateId=PackageFamilyName&market=US&languages=en-US&fieldsTemplate=Details&Value=Some.Game_abc";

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

    [Fact]
    public async Task An_app_microsoft_does_not_know_has_no_description()
    {
        using var http = new HttpClient(new FakeStore().On(Address, """{ "Products": [] }"""));

        Assert.Null(await new MicrosoftCatalog(http, _disk.Path).FindAsync("Some.Game_abc", CancellationToken.None));
    }
}
