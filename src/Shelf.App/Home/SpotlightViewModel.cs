using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shelf.App.Pictures;
using Shelf.App.Playing;
using Shelf.Core.Games;
using Shelf.Core.Text;

namespace Shelf.App.Home;

/// <summary>One of the games that take turns in the large banner.</summary>
internal sealed partial class SpotlightViewModel(LibraryEntry entry, GameLauncher launcher, INavigator navigator)
    : ObservableObject
{
    public string Name => entry.Game.Name;

    public Game Game => entry.Game;

    public IReadOnlyList<string?> Cover { get; } = ArtworkSources.Cover(entry.Game);

    public PlayButtonViewModel Play { get; } = new(entry.Game, launcher, navigator);

    public string History => (entry.IsStarted, entry.LastPlayed) switch
    {
        (true, null) => $"{Wording.PlayTime(entry.Played)} played",
        (true, var last) => $"{Wording.PlayTime(entry.Played)} played, last {Ago(last)}",
        (false, null) => "You haven't started this one yet",
        (false, var last) => $"Last played {Ago(last)}",
    };

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Null until the store page is known, so the banner doesn't swap pictures halfway.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string?>? Background { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<string?>? Logo { get; private set; }

    [ObservableProperty]
    public partial string? Summary { get; private set; }

    public void Describe(StorePage? page)
    {
        Background = ArtworkSources.Wide(entry.Game, page);
        Logo = ArtworkSources.Logo(entry.Game, page);
        Summary = page?.Summary;
    }

    private static string Ago(DateTimeOffset? moment) => Wording.Ago(moment, DateTimeOffset.Now).ToLowerInvariant();

    [RelayCommand]
    private void Open() => navigator.OpenGame(entry.Game.Id);
}
