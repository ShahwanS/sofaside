using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Pictures;
using Sofaside.Core.Games;
using Sofaside.Core.Text;

namespace Sofaside.App.Home;

/// <summary>One of the games that take turns in the large banner.</summary>
internal sealed partial class SpotlightViewModel : ObservableObject
{
    private readonly LibraryEntry _entry;
    private readonly INavigator _navigator;

    public SpotlightViewModel(LibraryEntry entry, PlayButtonViewModel play, INavigator navigator)
    {
        (_entry, Play, _navigator) = (entry, play, navigator);
        play.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PlayButtonViewModel.Session))
            {
                OnPropertyChanged(nameof(History));
            }
        };
    }

    public string Name => _entry.Game.Name;

    public Game Game => _entry.Game;

    public PlayButtonViewModel Play { get; }

    public string History => Play.Session ?? (_entry.IsStarted, _entry.LastPlayed) switch
    {
        (true, null) => $"{Wording.PlayTime(_entry.Played)} played",
        (true, var last) => $"{Wording.PlayTime(_entry.Played)} in total. Last played {Ago(last)}.",
        (false, null) when _entry.IsNeverPlayed => "You haven't started this one yet",
        (false, null) => "No hours yet. Sofaside counts from now on.",
        (false, var last) => $"Last played {Ago(last)}",
    };

    /// <summary>Null until the store page is known, so the banner doesn't swap pictures halfway.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string?>? Background { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<string?>? Logo { get; private set; }

    [ObservableProperty]
    public partial string? Summary { get; private set; }

    public void Describe(StorePage? page)
    {
        Background = ArtworkSources.Wide(_entry.Game, page);
        Logo = ArtworkSources.Logo(_entry.Game, page);
        Summary = page?.Summary;
    }

    private static string Ago(DateTimeOffset? moment) => Wording.Ago(moment, DateTimeOffset.Now).ToLowerInvariant();

    [RelayCommand]
    private void Open() => _navigator.OpenGame(_entry.Game.Id);
}
