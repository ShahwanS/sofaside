using System.Collections.Concurrent;
using System.Data.Common;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using Sofaside.App.Accounts;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure.Metadata;
using Sofaside.Infrastructure.Processes;
using Sofaside.Stores.BattleNet;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Itch;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Riot;
using Sofaside.Stores.Xbox;

namespace Sofaside.App.Playing;

/// <summary>
/// Finds out which version of each game is the newest, for stores whose launchers don't write it down or only notice
/// while they run. Steam says it in files on this PC. Amazon and Humble tell nobody but their own apps.
/// </summary>
internal sealed class NewerVersions(HttpClient http)
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(4);

    /// <summary>Patch notes can be written this long before the update is out.</summary>
    private static readonly TimeSpan UntilSurelyOut = TimeSpan.FromDays(3);

    private readonly ConcurrentDictionary<StoreId, PublishedVersions> _stores = new();
    private readonly GogBuilds _gog = new(http);
    private readonly BattleNetBuilds _blizzard = new(http);
    private readonly RiotBuilds _riot = new(http);
    private readonly ItchBuilds _itch = new(http);
    private DateTimeOffset _lastAsked;

    public PublishedVersions For(StoreId store) => _stores.GetOrAdd(store, _ => new PublishedVersions());

    public async Task LookAsync(AppServices services, CancellationToken cancellation)
    {
        if (!services.Settings.LookUpGamesOnline || DateTimeOffset.Now - _lastAsked < FreshFor)
        {
            return;
        }

        _lastAsked = DateTimeOffset.Now;
        await Task.WhenAll(
            AskEpicAsync(services, cancellation),
            AskGogAsync(services, cancellation),
            AskItchAsync(services, cancellation),
            AskWindowsAsync(services, cancellation),
            ForEachAsync(services, StoreId.BattleNet, "Battle.net", (entry, versions) =>
                _blizzard.FindVersionsAsync(
                    entry.Game.StoreGameId, entry.Game.InstallFolder ?? "", versions, cancellation)),
            ForEachAsync(services, StoreId.Riot, "Riot Games", (entry, versions) =>
                _riot.FindVersionsAsync(entry.Game.StoreGameId, versions, cancellation)),
            ReadPatchNotesAsync(services, StoreId.Ubisoft, cancellation),
            ReadPatchNotesAsync(services, StoreId.Ea, cancellation),
            ReadPatchNotesAsync(services, StoreId.Rockstar, cancellation));
    }

    private Task AskEpicAsync(AppServices services, CancellationToken cancellation)
    {
        var isSignedIn = services.Accounts.StatusOf(StoreId.Epic).State == AccountState.SignedIn;
        if (!isSignedIn || services.Accounts.Find(StoreId.Epic) is not EpicAccount epic
            || Installed(services, StoreId.Epic).Count == 0)
        {
            return Task.CompletedTask;
        }

        return TryAsync(services, "Epic Games", () => services.Accounts.AskAsync(StoreId.Epic, async session =>
        {
            await epic.FindVersionsAsync(session, For(StoreId.Epic), cancellation);
            return true;
        }));
    }

    private Task AskGogAsync(AppServices services, CancellationToken cancellation) => GogStore.HasGalaxy
        ? ForEachAsync(services, StoreId.Gog, "GOG", (entry, versions) =>
            _gog.FindVersionsAsync(entry.Game.StoreGameId, versions, cancellation))
        : Task.CompletedTask;

    private async Task AskItchAsync(AppServices services, CancellationToken cancellation)
    {
        IReadOnlyList<ItchBuild> builds = [];
        await TryAsync(services, "itch.io", () =>
        {
            builds = services.Launcher.Store<ItchStore>()?.FindBuilds() ?? [];
            return Task.CompletedTask;
        });
        foreach (var build in builds)
        {
            await TryAsync(services, "itch.io", () =>
                _itch.FindVersionAsync(build, For(StoreId.Itch), cancellation));
        }
    }

    /// <summary>Windows installs Xbox games, so it also knows about their updates.</summary>
    private Task AskWindowsAsync(AppServices services, CancellationToken cancellation) =>
        ForEachAsync(services, StoreId.Xbox, "Windows", async (entry, versions) =>
        {
            if (services.Launcher.Store<XboxStore>()?.FindProduct(entry.Game) is var (product, version))
            {
                var isOld = await XboxUpdateSearch.HasUpdateAsync(product, cancellation);
                versions.Set(entry.Game.StoreGameId, installed => isOld && installed == version);
            }
        });

    /// <summary>
    /// These stores only tell their own launchers, but the makers' patch notes are on Steam for everyone. A game that
    /// wasn't touched since then is old. One that was played since then got its update first.
    /// </summary>
    private Task ReadPatchNotesAsync(AppServices services, StoreId store, CancellationToken cancellation) =>
        ForEachAsync(services, store, "Steam", async (entry, versions) =>
        {
            if (await services.Facts.FindPageAsync(entry.Game) is { SteamAppId: { } number }
                && await SteamPatchNotes.FindNewestAsync(
                    http, number, DateTimeOffset.Now - UntilSurelyOut, cancellation) is { } newest)
            {
                var wasPlayedSince = entry.LastPlayed > newest + UntilSurelyOut;
                versions.Set(
                    entry.Game.StoreGameId, changed => !wasPlayedSince && LastChange.Parse(changed) < newest);
            }
        });

    private async Task ForEachAsync(
        AppServices services, StoreId store, string asked, Func<LibraryEntry, PublishedVersions, Task> ask)
    {
        foreach (var entry in Installed(services, store))
        {
            await TryAsync(services, asked, () => ask(entry, For(store)));
        }
    }

    private static List<LibraryEntry> Installed(AppServices services, StoreId store) =>
        services.Library.Entries.Where(entry => entry.Game.Store == store && entry.Game.IsInstalled).ToList();

    /// <summary>Without an answer nothing is called old, which is the right thing to show.</summary>
    private static async Task TryAsync(AppServices services, string store, Func<Task> ask)
    {
        try
        {
            await ask();
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or OperationCanceledException
            or InvalidOperationException or KeyNotFoundException or IOException or UnauthorizedAccessException
            or SignInRefusedException or DbException)
        {
            services.Log.Write($"Couldn't ask {store} for newer versions", problem);
        }
    }
}
