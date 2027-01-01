using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Sofaside.App.Startup;

namespace Sofaside.App.Preferences;

/// <summary>Looks through every store again, and says what came of it.</summary>
internal sealed partial class ScanViewModel(AppServices services) : ObservableObject
{
    private bool _isScanning;

    [ObservableProperty]
    public partial string Status { get; private set; } = "Your hours, order, collections and removed games stay.";

    /// <summary>Stays on meanwhile, because a controller would lose its place on a button that goes off.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task ScanAsync()
    {
        if (_isScanning)
        {
            return;
        }

        _isScanning = true;
        Status = "Reading your stores…";
        try
        {
            var before = AllGames().ToHashSet();
            await services.Updater.UpdateAsync(
                CancellationToken.None,
                new Progress<(int Done, int All)>(stores => Status = stores.Done < stores.All
                    ? $"Reading your stores… {stores.Done} of {stores.All}"
                    : "Looking up what's new…"));
            Status = Describe(AllGames().Count(game => !before.Contains(game)));
        }
        catch (SqliteException problem)
        {
            services.Log.Write("Couldn't save the games that were found", problem);
            Status = "Couldn't save what was found. Check that the disk isn't full.";
        }
        finally
        {
            _isScanning = false;
        }
    }

    /// <summary>With the removed ones, because a game that was put back isn't new.</summary>
    private IEnumerable<Guid> AllGames() => services.Library.Entries
        .Select(entry => entry.Game)
        .Concat(services.Library.HiddenGames)
        .Select(game => game.Id);

    private string Describe(int added)
    {
        var games = services.Library.Entries.Count;
        var found = added switch
        {
            0 => "Nothing new.",
            1 => "Found 1 new game.",
            _ => $"Found {added} new games.",
        };
        var broken = services.Updater.Results.Where(result => result.Failed).Select(r => r.Store.DisplayName).ToList();
        var failed = broken.Count > 0 ? $" Couldn't read {string.Join(" and ", broken)}." : "";
        return $"{found} You have {games} {(games == 1 ? "game" : "games")}.{failed}";
    }
}
