using System.Net.Http;
using System.Text.Json;
using Sofaside.App.Accounts;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Reading;

namespace Sofaside.App.Playing;

/// <summary>
/// Asks Epic and GOG which version of each game is the newest, because their launchers don't write it down. The
/// others say it in files on this PC, or not at all.
/// </summary>
internal sealed class NewerVersions(HttpClient http)
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(4);
    private readonly GogBuilds _builds = new(http);
    private DateTimeOffset _lastAsked;

    public PublishedVersions Epic { get; } = new();

    public PublishedVersions Gog { get; } = new();

    public async Task LookAsync(AppServices services, CancellationToken cancellation)
    {
        if (!services.Settings.LookUpGamesOnline || DateTimeOffset.Now - _lastAsked < FreshFor)
        {
            return;
        }

        _lastAsked = DateTimeOffset.Now;
        await Task.WhenAll(AskEpicAsync(services, cancellation), AskGogAsync(services, cancellation));
    }

    private Task AskEpicAsync(AppServices services, CancellationToken cancellation)
    {
        var isSignedIn = services.Accounts.StatusOf(StoreId.Epic).State == AccountState.SignedIn;
        if (!isSignedIn || services.Accounts.Find(StoreId.Epic) is not EpicAccount epic
            || !Installed(services, StoreId.Epic).Any())
        {
            return Task.CompletedTask;
        }

        return TryAsync(services, "Epic Games", () => services.Accounts.AskAsync(StoreId.Epic, async session =>
        {
            await epic.FindVersionsAsync(session, Epic, cancellation);
            return true;
        }));
    }

    private async Task AskGogAsync(AppServices services, CancellationToken cancellation)
    {
        if (!GogStore.HasGalaxy)
        {
            return;
        }

        foreach (var game in Installed(services, StoreId.Gog).ToList())
        {
            await TryAsync(services, "GOG", () => _builds.FindVersionsAsync(game.StoreGameId, Gog, cancellation));
        }
    }

    private static IEnumerable<Game> Installed(AppServices services, StoreId store) =>
        services.Library.Entries.Select(entry => entry.Game).Where(game => game.Store == store && game.IsInstalled);

    /// <summary>Without an answer nothing is called old, which is the right thing to show.</summary>
    private static async Task TryAsync(AppServices services, string store, Func<Task> ask)
    {
        try
        {
            await ask();
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or OperationCanceledException
            or InvalidOperationException or SignInRefusedException)
        {
            services.Log.Write($"Couldn't ask {store} for newer versions", problem);
        }
    }
}
