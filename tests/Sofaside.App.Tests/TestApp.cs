using System.IO;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Processes;
using Sofaside.Stores.Reading;

namespace Sofaside.App.Tests;

/// <summary>The app's real parts on an empty data folder, plus a record of where pages wanted to go.</summary>
internal sealed class TestApp : INavigator, IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sofaside-app-" + Guid.NewGuid().ToString("N"));

    public TestApp()
    {
        Services = Open();
        Services.ChangeSettings(_ => new Settings { LookUpGamesOnline = false, SeenVersion = "99.0" });
    }

    /// <summary>What a scan reads, instead of the stores on this PC.</summary>
    public List<IGameStore> Stores { get; } = [];

    /// <summary>What Windows says is installed.</summary>
    public List<RegistryRecord> Programs { get; } = [];

    public List<RunningProgram> Running { get; } = [];

    public AppServices Services { get; private set; }
    public List<string> Messages { get; } = [];
    public bool WentHome { get; private set; }
    public bool WentBack { get; private set; }
    public Guid? OpenedGame { get; private set; }
    public Question? Asked { get; private set; }

    public static FoundGame Found(string name, bool isInstalled = true, double hours = 0, params string[] genres) =>
        new()
        {
            StoreGameId = name,
            Name = name,
            IsInstalled = isInstalled,
            Played = TimeSpan.FromHours(hours),
            Details = GameDetails.Empty with { Genres = genres },
        };

    public void Add(StoreId store, params FoundGame[] games) => Services.Library.Apply(new StoreScan(store, games));

    /// <summary>As if Sofaside was closed and opened again.</summary>
    public void Restart()
    {
        Services.Dispose();
        Services = Open();
    }

    public Game Find(string name) => Services.Library.Entries.Single(entry => entry.Game.Name == name).Game;

    public void ShowHome() => WentHome = true;

    public void ShowLibrary()
    {
    }

    public void OpenGame(Guid id) => OpenedGame = id;

    public void EditGame(Guid id)
    {
    }

    public void RemoveGame(Guid id) => Services.Library.Update(id, game => game with { IsHidden = true });

    public void AddGames()
    {
    }

    public void ShowWhatsNew()
    {
    }

    public void ShowGenre(string genre)
    {
    }

    public void ShowCollection(string collection)
    {
    }

    public void GoBack() => WentBack = true;

    public void ShowScreenshots(IReadOnlyList<string> screenshots, int first)
    {
    }

    public void ShowTrailers(IReadOnlyList<Trailer> trailers, int first)
    {
    }

    public Task RefreshLibraryAsync(CancellationToken cancellation = default) => Task.CompletedTask;

    public void Say(string message) => Messages.Add(message);

    public void Ask(Question question) => Asked = question;

    public void Dispose()
    {
        Services.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private AppServices Open() => new(new AppFolders(_folder))
    {
        Refresher = new LibraryRefresher(Stores, new LogFile(Path.Combine(_folder, "refresh.log"))),
        InstalledPrograms = () => Programs,
        RunningPrograms = () => Running,
    };
}
