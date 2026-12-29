using System.IO;
using System.Net;
using System.Net.Http;
using Sofaside.App.Accounts;
using Sofaside.App.Playing;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Downloads;

namespace Sofaside.App.Tests;

public sealed class OwnInstallsTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("sofaside-installs-").FullName;
    private readonly Shop _shop = new();
    private readonly HttpClient _http;
    private readonly List<string> _messages = [];
    private readonly List<string> _ran = [];
    private int _answer;

    public OwnInstallsTests()
    {
        _http = new HttpClient(_shop);
        _app.Add(StoreId.Gog, TestApp.Found("Fez: Deluxe", isInstalled: false));
    }

    private Game Game => _app.Find("Fez: Deluxe");

    private string Downloads => Path.Combine(_folder, ".sofaside-downloads", Game.StoreGameId);

    public void Dispose()
    {
        _http.Dispose();
        _app.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Downloads_every_file_and_runs_the_first()
    {
        _app.Services.Library.Update(Game.Id, game => game with { StoreGameId = "7" });
        var installs = await OpenAsync();

        installs.Toggle(Game);
        await installs.WaitAsync(Game);

        var program = Path.Combine(Downloads, "setup.exe");
        Assert.Equal([$"{program} to {Path.Combine(_folder, "Fez Deluxe")}"], _ran);
        Assert.Equal(["Fez: Deluxe is ready to play."], _messages);
        Assert.Empty(installs.FindInstalls());
        Assert.False(Directory.Exists(Downloads));
    }

    [Fact]
    public async Task A_paused_download_stops_and_goes_on()
    {
        _app.Services.Library.Update(Game.Id, game => game with { StoreGameId = "7" });
        var installs = await OpenAsync();
        _shop.Gate = new TaskCompletionSource();

        installs.Toggle(Game);
        Assert.True(installs.IsBusy);
        installs.Toggle(Game);
        await installs.WaitAsync(Game);
        Assert.True(Assert.Single(installs.FindInstalls()).IsPaused);
        Assert.False(installs.IsBusy);
        Assert.Empty(_ran);

        _shop.Gate = null;
        installs.Toggle(Game);
        await installs.WaitAsync(Game);
        Assert.Single(_ran);
    }

    [Fact]
    public async Task Tries_again_when_the_connection_fails()
    {
        _app.Services.Library.Update(Game.Id, game => game with { StoreGameId = "7" });
        _shop.Failures = 2;
        var installs = await OpenAsync();

        installs.Toggle(Game);
        await installs.WaitAsync(Game);

        Assert.Single(_ran);
    }

    [Fact]
    public async Task A_failed_installer_keeps_the_download()
    {
        _app.Services.Library.Update(Game.Id, game => game with { StoreGameId = "7" });
        _answer = 2;
        var installs = await OpenAsync();

        installs.Toggle(Game);
        await installs.WaitAsync(Game);

        Assert.Equal(["The installer of Fez: Deluxe stopped before it was done."], _messages);
        Assert.True(File.Exists(Path.Combine(Downloads, "setup.exe")));
        Assert.True(Assert.Single(installs.FindInstalls()).IsPaused);

        // Installed some other way after all: then the download isn't needed any more.
        var reopened = await OpenAsync();
        reopened.CleanUp([Game]);
        Assert.False(Directory.Exists(Downloads));
    }

    [Fact]
    public async Task Only_signed_in_users_can_install_and_only_from_that_store()
    {
        _app.Add(StoreId.Steam, TestApp.Found("Portal", isInstalled: false));

        Assert.False(Open(CreateAccounts()).CanInstall(Game));
        Assert.True((await OpenAsync()).CanInstall(Game));
        Assert.False((await OpenAsync()).CanInstall(_app.Find("Portal")));
    }

    [Fact]
    public void A_folder_that_holds_something_else_is_left_alone()
    {
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Fez")).FullName, "x"), "");

        Assert.Equal(Path.Combine(_folder, "Fez (gog)"), InstallLocation.FolderFor(_folder, "Fez", "gog"));
        Assert.Equal(Path.Combine(_folder, "gog"), InstallLocation.FolderFor(_folder, "..", "gog"));
    }

    private StoreAccounts CreateAccounts()
    {
        var log = new LogFile(Path.Combine(_folder, "test.log"));
        return new StoreAccounts([new FakeAccount()], new SignInKeys(Path.Combine(_folder, "keys"), log), log);
    }

    private async Task<OwnInstalls> OpenAsync()
    {
        var accounts = CreateAccounts();
        await accounts.SignInAsync(new FakeAccount(), "code");
        return Open(accounts);
    }

    private OwnInstalls Open(StoreAccounts accounts)
    {
        var log = new LogFile(Path.Combine(_folder, "test.log"));
        var installs = new OwnInstalls(_shop, accounts, new FileDownloader(_http), () => _folder, log)
        {
            BetweenTries = TimeSpan.Zero,
            RunInstaller = (path, options) =>
            {
                Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "setup-1.bin")));
                _ran.Add($"{path} {options}");
                return Task.FromResult(_answer);
            },
        };
        installs.MessageShown += (_, message) => _messages.Add(message);
        return installs;
    }

    /// <summary>Offers an installer of two files, and hands them out.</summary>
    private sealed class Shop : HttpMessageHandler, IOffersInstallers
    {
        public TaskCompletionSource? Gate { get; set; }
        public int Failures { get; set; }
        public StoreId Store => StoreId.Gog;

        public Task<IReadOnlyList<InstallerFile>> FindInstallerAsync(
            string storeGameId, StoreSession session, CancellationToken cancellation) =>
            Task.FromResult<IReadOnlyList<InstallerFile>>(
            [
                new InstallerFile("setup.exe", new Uri("https://cdn.test/setup.exe"), 4, null),
                new InstallerFile("setup-1.bin", new Uri("https://cdn.test/setup-1.bin"), 4, null),
            ]);

        public string OptionsFor(string folder) => "to " + folder;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken token)
        {
            await (Gate?.Task.WaitAsync(token) ?? Task.CompletedTask);
            return Failures-- > 0
                ? throw new HttpRequestException("no connection")
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("game") };
        }
    }
}
