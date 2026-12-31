using Sofaside.App.Pictures;
using Sofaside.App.Startup;
using Sofaside.Core.Stores;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Playing;

/// <summary>
/// Brings the library up to date, quickest things first: what is on this PC, what the user's accounts own, games
/// without a store, the wishlist, and covers that are still missing.
/// </summary>
internal sealed class LibraryUpdater(AppServices services)
{
    private Task _last = Task.CompletedTask;

    /// <summary>Raised after each step that may have changed what the pages show.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised when there are games without a store that weren't there before.</summary>
    public event EventHandler? NewGamesFound;

    /// <summary>What each store said last. Empty until the first look is done.</summary>
    public IReadOnlyList<StoreResult> Results { get; private set; } = [];

    /// <summary>Two updates never run at once: the second waits for the first.</summary>
    /// <param name="cancellation">Stops the update.</param>
    /// <param name="progress">Told how many stores were read, of how many.</param>
    public Task UpdateAsync(CancellationToken cancellation, IProgress<(int Done, int All)>? progress = null) =>
        _last = UpdateAfterAsync(_last, cancellation, progress);

    private async Task UpdateAfterAsync(
        Task previous, CancellationToken cancellation, IProgress<(int Done, int All)>? progress)
    {
        await previous.ConfigureAwait(
            ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        CorrectNames();
        Results = await services.Refresher.ReadAllAsync(cancellation, progress);
        foreach (var scan in Results.Select(result => result.Scan).OfType<StoreScan>())
        {
            services.Library.Apply(scan);
        }

        if (services.Settings.InstallFolder is not null)
        {
            services.OwnInstalls.CleanUp(
                services.Library.Entries.Select(entry => entry.Game).Where(game => game.IsInstalled));
        }

        ShowChanges();
        await AddOwnedGamesAsync(cancellation);
        ShowChanges();
        if (await services.NewGames.RefreshAsync(cancellation))
        {
            ShowChanges();
            NewGamesFound?.Invoke(this, EventArgs.Empty);
        }

        await services.RefreshWishlistAsync(ShowChanges, cancellation);
        if (await new MissingCovers(services).FindAsync(cancellation))
        {
            ShowChanges();
        }
    }

    private async Task AddOwnedGamesAsync(CancellationToken cancellation)
    {
        foreach (var owned in await services.Accounts.FindGamesAsync(cancellation))
        {
            // Without knowing what is installed, taking these in would make every game look uninstalled.
            var local = Results.First(result => result.Store.Id == owned.Store);
            if (!local.Failed)
            {
                var scan = local.Scan ?? new StoreScan(owned.Store, []);
                services.Library.Apply(scan.WithOwned(owned.Games));
            }
        }
    }

    private void CorrectNames()
    {
        foreach (var game in services.Library.Entries.Select(entry => entry.Game).ToList())
        {
            if (ManualStore.CorrectName(game) is { } name)
            {
                services.Library.Update(game.Id, wrong => wrong.WithName(name));
            }
        }
    }

    private void ShowChanges() => Changed?.Invoke(this, EventArgs.Empty);
}
