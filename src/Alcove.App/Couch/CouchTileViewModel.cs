using Alcove.App.Home;
using Alcove.App.Pictures;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Alcove.App.Couch;

/// <summary>One square in the row of couch mode: a game, or the way to the library at the end.</summary>
/// <param name="spotlight">The game, or null for the library.</param>
internal sealed partial class CouchTileViewModel(SpotlightViewModel? spotlight) : ObservableObject
{
    public SpotlightViewModel? Spotlight => spotlight;

    public bool IsLibrary => spotlight is null;

    public string Name => spotlight?.Name ?? "Library";

    public IReadOnlyList<string?> Cover { get; } = spotlight is null ? [] : ArtworkSources.Cover(spotlight.Game);

    /// <summary>Drawn large. Only this one can have focus, so coming back to the row leads to it.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
