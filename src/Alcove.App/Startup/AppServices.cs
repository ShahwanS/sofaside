using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using Alcove.App.Accounts;
using Alcove.App.Adding;
using Alcove.App.FreeGames;
using Alcove.App.Pictures;
using Alcove.App.Playing;
using Alcove.Core;
using Alcove.Core.Discovery;
using Alcove.Core.Games;
using Alcove.Core.Hours;
using Alcove.Core.Stores;
using Alcove.Infrastructure;
using Alcove.Infrastructure.Database;
using Alcove.Infrastructure.Metadata;
using Alcove.Infrastructure.Pictures;
using Alcove.Infrastructure.Processes;
using Alcove.Stores.Epic;
using Alcove.Stores.Gog;
using Alcove.Stores.Reading;
using Alcove.Stores.Steam;
using Microsoft.Data.Sqlite;

namespace Alcove.App.Startup;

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

    private readonly SettingsStorage _settingsStorage;
    private readonly StorePages _storePages;
    private readonly SteamWishlist _wishlists;
    private readonly SteamStore _steam = new(SteamStore.Locate());

    public AppServices(AppFolders folders)
    {
        Folders = folders;
        Log = new LogFile(folders.LogFile("alcove"));
        var database = new AlcoveDatabase(folders.Database);
        Backups = new Backups(database, folders.Backups);
        FinishRestore();
        _settingsStorage = new SettingsStorage(database);
        _storePages = new StorePages(folders.StorePages, _http, Log);
        _wishlists = new SteamWishlist(folders.StorePages, _http, Log);
        Settings = _settingsStorage.Load();
        Sessions = new SessionLog(database);
        Library = new Library(new LibraryStorage(database), Sessions);
        PictureFiles = new PictureFiles(folders.Artwork, _http, Log);
        Pictures = new PictureLoader(PictureFiles, () => Settings.LookUpGamesOnline, Log);
        Stores = KnownStores.Create(_steam);
        Accounts = CreateAccounts();
        Giveaways = new GiveawayFinder(
            [new EpicGiveaways(_http), new GogGiveaways(_http), new SteamGiveaways(_http)], Log);
        Installs = new InstallWatcher(Stores.OfType<IReportsInstalls>().ToList());
        Launcher = new GameLauncher(Stores, Sessions, Installs, Log);
        Refresher = new LibraryRefresher(Stores, Log);
        NewGames = new NewGames(this, Log);
        Updater = new LibraryUpdater(this);
    }

    public event EventHandler? SettingsChanged;

    /// <summary>Raised when Alcove has to close and open again, to start from a restored backup.</summary>
    public event EventHandler? RestartNeeded;

    /// <summary>Windows may think the user lives elsewhere, but this is how they write dates and prices.</summary>
    public static string Country => CountryOf(CultureInfo.CurrentCulture);

    public AppFolders Folders { get; }
    public LogFile Log { get; }
    public Backups Backups { get; }
    public ISessionLog Sessions { get; }
    public Library Library { get; }
    public PictureFiles PictureFiles { get; }
    public PictureLoader Pictures { get; }
    public IReadOnlyList<IGameStore> Stores { get; }
    public StoreAccounts Accounts { get; }
    public GiveawayFinder Giveaways { get; }
    public InstallWatcher Installs { get; }
    public GameLauncher Launcher { get; }
    public LibraryRefresher Refresher { get; }
    public NewGames NewGames { get; }
    public LibraryUpdater Updater { get; }
    public Settings Settings { get; private set; }

    /// <summary>Empty until it was read, and when the user doesn't want anything looked up online.</summary>
    public IReadOnlyList<Wish> Wishlist { get; private set; } = [];

    /// <summary>What Windows says is installed. Tests bring their own list.</summary>
    public Func<IReadOnlyList<RegistryRecord>> InstalledPrograms { get; init; } = RegistryRecord.InstalledPrograms;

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

    /// <summary>
    /// Steam needs about 25 seconds to start, and its games wait for it. Starting it with Alcove hides that wait.
    /// </summary>
    public void StartSteamEarly()
    {
        var hasGames = Library.Entries.Any(entry =>
            entry.Game.IsInstalled && entry.Game.Store == StoreId.Steam);
        if (Settings.StartSteamEarly && hasGames && FindSteamAccount() is not null && !SteamStore.IsRunning()
            && _steam.GetBackgroundTarget() is { } steam)
        {
            Launcher.TryOpen(steam);
        }
    }

    public Task<string?> FindTitleAsync(string name, CancellationToken cancellation) =>
        _storePages.FindTitleAsync(name, cancellation);

    public void ForgetStorePage(Game game) => _storePages.Forget(game);

    /// <summary>Games from stores without pictures borrow Steam's cover, if Steam sells them too.</summary>
    /// <returns>True when a cover was found.</returns>
    public async Task<bool> FindMissingCoversAsync(CancellationToken cancellation)
    {
        var foundAny = false;
        foreach (var game in Library.Entries.Select(entry => entry.Game).Where(game => game.Artwork.Cover is null))
        {
            if (cancellation.IsCancellationRequested || !Settings.LookUpGamesOnline)
            {
                break;
            }

            var appId = (await FindStorePageAsync(game))?.SteamAppId;
            var cover = ArtworkSources.CoverOnSteam(appId?.ToString(CultureInfo.InvariantCulture));
            if (cover is not null && await PictureFiles.GetAsync(cover, mayDownload: true) is not null)
            {
                Library.Update(game.Id, current => current with { Artwork = current.Artwork with { Cover = cover } });
                foundAny = true;
            }
        }

        return foundAny;
    }

    /// <summary>Some people use a language without a country, or one for a whole continent.</summary>
    internal static string CountryOf(CultureInfo culture)
    {
        var written = culture.Name.Split('-')[^1];
        var isCountry = !culture.IsNeutralCulture && written.Length == 2 && written.All(char.IsAsciiLetterUpper);
        return isCountry ? written : RegionInfo.CurrentRegion.TwoLetterISORegionName;
    }

    public void Dispose()
    {
        Pictures.Dispose();
        PictureFiles.Dispose();
        _http.Dispose();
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
            new GogAccount(_http, Path.Combine(Folders.Catalogue, "gog")),
        ],
        new SignInKeys(Folders.SignInKeys, Log),
        Log);
}
