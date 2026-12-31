using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using Microsoft.Data.Sqlite;
using Sofaside.App.Accounts;
using Sofaside.App.Adding;
using Sofaside.App.FreeGames;
using Sofaside.App.Input;
using Sofaside.App.Pictures;
using Sofaside.App.Playing;
using Sofaside.App.Preferences;
using Sofaside.App.Updates;
using Sofaside.App.WhatsNew;
using Sofaside.Core;
using Sofaside.Core.Discovery;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Database;
using Sofaside.Infrastructure.Downloads;
using Sofaside.Infrastructure.Metadata;
using Sofaside.Infrastructure.Pictures;
using Sofaside.Infrastructure.Processes;
using Sofaside.Infrastructure.Updates;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Riot;
using Sofaside.Stores.Steam;
using Sofaside.Stores.Xbox;

namespace Sofaside.App.Startup;

/// <summary>
/// Builds the app's parts and connects them. This is the only place that knows every concrete class, so there is no
/// need for a dependency injection framework.
/// </summary>
internal sealed class AppServices : IDisposable
{
    private readonly HttpClient _http =
        new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };

    /// <summary>Doesn't follow redirects or keep cookies.</summary>
    private readonly HttpClient _plainHttp =
        new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };

    private readonly SettingsStorage _settingsStorage;
    private readonly StorePages _storePages;
    private readonly SteamWishlist _wishlists;
    private readonly GamesDatabase _descriptions;
    private readonly SteamStore _steam = new(SteamStore.Locate());

    public AppServices(AppFolders folders)
    {
        Folders = folders;
        Log = new LogFile(folders.LogFile("sofaside"));
        var database = new SofasideDatabase(folders.Database);
        Backups = new Backups(database, folders.Backups);
        FinishRestore();
        _settingsStorage = new SettingsStorage(database);
        _storePages = new StorePages(folders.StorePages, _http, Log);
        _wishlists = new SteamWishlist(folders.StorePages, _http, Log);
        Settings = _settingsStorage.Load();
        Sessions = new SessionLog(database);
        Library = new Library(new LibraryStorage(database), Sessions);
        PictureFiles = new PictureFiles(folders.Artwork, _http, Log);
        SmallPictures = new SmallPictures(folders.SmallArtwork, Log);
        Pictures = new PictureLoader(PictureFiles, SmallPictures, () => Settings.LookUpGamesOnline, Log);
        Versions = new NewerVersions(_http);
        Stores = KnownStores.Create(_steam, Versions);
        _descriptions = new GamesDatabase(_http, Path.Combine(folders.Catalogue, "gog"));
        GogCatalog = new GogCatalog(_http, Path.Combine(folders.Catalogue, "gog-names"));
        Microsoft = new MicrosoftCatalog(_http, Path.Combine(folders.Catalogue, "microsoft"));
        Accounts = CreateAccounts();
        Giveaways = new GiveawayFinder(
            [
                new EpicGiveaways(_http), new GogGiveaways(_http), new SteamGiveaways(_http),
                new GiveawayList(_http),
            ],
            Log);
        OwnInstalls = new OwnInstalls(
            new GogInstallers(_http), Accounts, new FileDownloader(_http), ChooseInstallFolder, Log)
        {
            RunInstaller = InstallerProgram.RunAsync,
        };
        Installs = new InstallWatcher([.. Stores.OfType<IReportsInstalls>(), OwnInstalls]);
        var playing = new PlayingGames(Library, () => RunningPrograms());
        Launcher = new GameLauncher(
            Stores,
            Library,
            playing,
            new StartingGames(TimeProvider.System),
            new GameEnder(playing, Log),
        Scan = new ScanViewModel(this);
            Installs,
            OwnInstalls,
            Log);
        Refresher = new LibraryRefresher(Stores, Log);
        NewGames = new NewGames(this, Log);
        Updater = new LibraryUpdater(this);
        Updates = new AppUpdates(new UpdateSource(_http), new UpdateFolder(folders.Updates, _http), Log);
        Update = new UpdateViewModel(Updates, Restart);
    }

    public event EventHandler? SettingsChanged;

    /// <summary>Raised when Sofaside has to close and open again, to start from a restored backup.</summary>
    public event EventHandler? RestartNeeded;

    /// <summary>Windows may think the user lives elsewhere, but this is how they write dates and prices.</summary>
    public static string Country => CountryOf(CultureInfo.CurrentCulture);

    public AppFolders Folders { get; }
    public LogFile Log { get; }
    public Backups Backups { get; }
    public ISessionLog Sessions { get; }
    public Library Library { get; }
    public PictureFiles PictureFiles { get; }
    public SmallPictures SmallPictures { get; }
    public NewerVersions Versions { get; }
    public GogCatalog GogCatalog { get; }
    public MicrosoftCatalog Microsoft { get; }
    public PictureLoader Pictures { get; }
    public IReadOnlyList<IGameStore> Stores { get; }
    public StoreAccounts Accounts { get; }
    public GiveawayFinder Giveaways { get; }
    public InstallWatcher Installs { get; }
    public OwnInstalls OwnInstalls { get; }
    public GameLauncher Launcher { get; }
    public ScanViewModel Scan { get; }

    /// <summary>Reads every store. Tests bring their own.</summary>
    public LibraryRefresher Refresher { get; init; }

    public NewGames NewGames { get; }
    public LibraryUpdater Updater { get; }
    public AppUpdates Updates { get; }
    public UpdateViewModel Update { get; }
    public ControllerInfo Controller { get; } = new();
    public Settings Settings { get; private set; }

    /// <summary>Empty until it was read, and when the user doesn't want anything looked up online.</summary>
    public IReadOnlyList<Wish> Wishlist { get; private set; } = [];

    /// <summary>What Windows says is installed. Tests bring their own list.</summary>
    public Func<IReadOnlyList<RegistryRecord>> InstalledPrograms { get; init; } = RegistryRecord.InstalledPrograms;

    /// <summary>What is running on this PC. Tests bring their own list.</summary>
    public Func<IReadOnlyList<RunningProgram>> RunningPrograms { get; init; } = new RunningPrograms().List;

    /// <summary>False in tests, which must not replace the program they test.</summary>
    public bool UpdatesItself { get; init; }

    /// <summary>Null in tests, which must not change what starts with Windows.</summary>
    public HoursHelper? HoursHelper { get; init; }

    /// <summary>Null in tests, which must not add anything to the Start menu.</summary>
    public StartMenuShortcut? StartMenu { get; init; }

    public void ChangeSettings(Func<Settings, Settings> change)
    {
        Settings = change(Settings);
        _settingsStorage.Save(Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Restart() => RestartNeeded?.Invoke(this, EventArgs.Empty);

    /// <summary>The saved store page, or a new one if the user allows looking games up online.</summary>
    public async Task<StorePage?> FindStorePageAsync(Game game) =>
        Settings.LookUpGamesOnline
            ? await _storePages.GetAsync(game, CancellationToken.None)
            : _storePages.FindSaved(game);

    /// <summary>Shows the saved wishlist at once and then asks Steam for the current one.</summary>
    /// <param name="onChange">Called each time there is something new to show.</param>
    /// <param name="cancellation">Stops the request.</param>
    public async Task RefreshWishlistAsync(Action onChange, CancellationToken cancellation)
    {
        if (!Settings.LookUpGamesOnline || FindSteamAccount() is not { } account)
        {
            Show([]);
            return;
        }

        if (Wishlist.Count == 0)
        {
            Show(_wishlists.LoadSaved(account));
        }

        Show(await _wishlists.FetchAsync(account, Country, cancellation) ?? Wishlist);

        void Show(IReadOnlyList<Wish> wishes)
        {
            if (!wishes.SequenceEqual(Wishlist))
            {
                Wishlist = wishes;
                onChange();
            }
        }
    }

    /// <summary>For games that Steam may not have: GOG's public list knows Riot's, and Microsoft its own.</summary>
    public Task<GameDescription?> DescribeAsync(Game game, CancellationToken cancellation) =>
        game.Store == StoreId.Riot
            ? _descriptions.FindAsync("riot", RiotStore.NameInDatabase(game), cancellation)
            : game.Store == StoreId.Xbox
                ? Microsoft.FindAsync(game.StoreGameId, cancellation)
                : Task.FromResult<GameDescription?>(null);

    public Task<string?> FindTitleAsync(string name, CancellationToken cancellation) =>
        _storePages.FindTitleAsync(name, cancellation);

    public void ForgetStorePage(Game game) => _storePages.Forget(game);

    /// <summary>Remembered from the first time on, so a download that was paused is found again.</summary>
    private string ChooseInstallFolder()
    {
        if (Settings.InstallFolder is null)
        {
            ChangeSettings(settings => settings with
            {
                InstallFolder = InstallLocation.Suggest(StoreId.Gog, Library.Entries),
            });
        }

        return Settings.InstallFolder!;
    }

    /// <summary>Some people use a language without a country, or one for a whole continent.</summary>
    internal static string CountryOf(CultureInfo culture)
    {
        var written = culture.Name.Split('-')[^1];
        var isCountry = !culture.IsNeutralCulture && written.Length == 2 && written.All(char.IsAsciiLetterUpper);
        return isCountry ? written : RegionInfo.CurrentRegion.TwoLetterISORegionName;
    }

    /// <summary>True once after each update that brought something to tell.</summary>
    public bool TakeUnreadNews()
    {
        if (Settings.NeedsWelcome || !ReleaseNotes.HasNewsSince(Settings.SeenVersion, AppUpdates.Current))
        {
            return false;
        }

        ChangeSettings(before => before with { SeenVersion = AppUpdates.Current.ToString() });
        return true;
    }

    public void Dispose()
    {
        Pictures.Dispose();
        PictureFiles.Dispose();
        _http.Dispose();
        _plainHttp.Dispose();
    }

    private void FinishRestore()
    {
        try
        {
            Backups.FinishRestore();
        }
        catch (Exception problem) when (problem is SqliteException or IOException or UnauthorizedAccessException)
        {
            // The library from before is still there, so open that. The backup waits for the next start.
            Log.Write("Couldn't restore the backup", problem);
        }
    }

    private long? FindSteamAccount()
    {
        try
        {
            return _steam.FindAccount();
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Log.Write("Couldn't read which Steam account is in use", problem);
            return null;
        }
    }

    private StoreAccounts CreateAccounts() => new(
        [
            new EpicAccount(_http, Path.Combine(Folders.Catalogue, "epic")),
            new GogAccount(_http, _descriptions),
            new SteamAccount(_plainHttp, _steam.FindUserName),
        ],
        new SignInKeys(Folders.SignInKeys, Log),
        Log);
}
