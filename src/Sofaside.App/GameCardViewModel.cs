using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Pictures;
using Sofaside.Core.Games;

namespace Sofaside.App;

/// <summary>A game from the library.</summary>
/// <param name="entry">The game.</param>
/// <param name="note">The line below its name.</param>
/// <param name="navigator">Opens the game's page.</param>
/// <param name="isDimmed">Whether to hold it back, as the library does for games that aren't installed.</param>
internal sealed partial class GameCardViewModel(
    LibraryEntry entry,
    string note,
    INavigator navigator,
    bool isDimmed = false)
    : CardViewModel
{
    public Game Game => entry.Game;

    public override string Name => entry.Game.Name;

    public override string Note => note;

    public override bool IsDimmed => isDimmed;

    /// <summary>Its page is open beside the library's list.</summary>
    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    public override IReadOnlyList<string?> Cover { get; } = ArtworkSources.Cover(entry.Game);

    public override object Look => (entry.Game.Id, note, entry.Game.Look);

    protected override void Open() => navigator.OpenGame(entry.Game.Id);

    [RelayCommand]
    private void Edit() => navigator.EditGame(entry.Game.Id);

    [RelayCommand]
    private void Remove() => navigator.RemoveGame(entry.Game.Id);
}
