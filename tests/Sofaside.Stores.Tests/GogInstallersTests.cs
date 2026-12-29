using Sofaside.Core.Stores;
using Sofaside.Stores.Gog;

namespace Sofaside.Stores.Tests;

public sealed class GogInstallersTests : IDisposable
{
    private const string Product = "https://api.gog.com/products/7";
    private static readonly StoreSession Session = new("42", "Sam", "access", "refresh", DateTimeOffset.MaxValue);
    private readonly FakeStore _gog = new();
    private readonly HttpClient _http;
    private readonly GogInstallers _installers;

    public GogInstallersTests()
    {
        _http = new HttpClient(_gog);
        _installers = new GogInstallers(_http);
    }

    public void Dispose() => _http.Dispose();

    [Fact]
    public async Task Finds_every_file_of_the_windows_installer()
    {
        _gog
            .On(Product + "?expand=downloads", """
                { "downloads": { "installers": [
                  { "os": "mac", "language": "en", "files": [] },
                  { "os": "windows", "language": "xx", "files": [] },
                  { "os": "windows", "language": "en", "files": [
                    { "size": 10, "downlink": "https://api.gog.com/products/7/downlink/installer/en1installer0" },
                    { "size": 20, "downlink": "https://api.gog.com/products/7/downlink/installer/en1installer1" }] }
                ] } }
                """)
            .On(Product + "/downlink/installer/en1installer0", """
                { "downlink": "https://cdn.test/a/setup_game.exe?key=1", "checksum": "https://cdn.test/a.xml" }
                """)
            .On(Product + "/downlink/installer/en1installer1", """
                { "downlink": "https://cdn.test/a/setup_game-1.bin?key=2", "checksum": "" }
                """)
            .On("https://cdn.test/a.xml", """<file name="setup_game.exe" md5="abc" total_size="11"></file>""");

        var files = await _installers.FindInstallerAsync("7", Session, CancellationToken.None);

        Assert.Equal(
            [
                new InstallerFile("setup_game.exe", new Uri("https://cdn.test/a/setup_game.exe?key=1"), 11, "abc"),
                new InstallerFile("setup_game-1.bin", new Uri("https://cdn.test/a/setup_game-1.bin?key=2"), 20, null),
            ],
            files);
        Assert.All(_gog.Asked, asked => Assert.Equal(
            asked.Address.Contains("downlink", StringComparison.Ordinal) ? "access" : null, asked.Token));
    }

    [Fact]
    public async Task The_token_never_goes_to_another_address()
    {
        _gog.On(Product, """
            { "downloads": { "installers": [
              { "os": "windows", "language": "en", "files": [{ "downlink": "https://api.gog.com.evil.test/x" }] }] } }
            """);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => _installers.FindInstallerAsync("7", Session, CancellationToken.None));

        Assert.Single(_gog.Asked);
    }
}
