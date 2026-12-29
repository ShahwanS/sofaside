using Sofaside.Core.Games;

namespace Sofaside.App.Shell;

/// <summary>Trailers that play in the window.</summary>
/// <param name="trailers">All trailers of the game.</param>
/// <param name="first">The one to begin with.</param>
/// <param name="playerFolder">Where the player may keep its own files.</param>
internal sealed class TrailerViewModel(IReadOnlyList<Trailer> trailers, int first, string playerFolder)
    : ViewerViewModel(trailers.Count, first)
{
    public string PlayerFolder => playerFolder;

    public override string Address => trailers[Index].Stream;

    public override string Caption => $"{base.Caption}   ·   {trailers[Index].Name}";
}
