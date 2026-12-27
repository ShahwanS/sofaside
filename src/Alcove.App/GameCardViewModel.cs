using Alcove.App.Pictures;
using Alcove.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App;

/// <summary>One cover, wherever it appears.</summary>
/// <param name="entry">The game.</param>
/// <param name="note">The line below its name.</param>
/// <param name="navigator">Opens the game's page.</param>
/// <param name="isDimmed">Whether to hold it back, as the library does for games that aren't installed.</param>
internal sealed partial class GameCardViewModel(
    LibraryEntry entry,
    string note,
    INavigator navigator,
    bool isDimmed = false)
    : ObservableObject
{
    public Game Game => entry.Game;

    public string Name => entry.Game.Name;

    public string Note => note;

    public bool IsDimmed => isDimmed;

    public IReadOnlyList<string?> Cover { get; } = ArtworkSources.Cover(entry.Game);

    [RelayCommand]
    private void Open() => navigator.OpenGame(entry.Game.Id);
}
