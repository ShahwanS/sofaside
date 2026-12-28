using Alcove.Core.Games;

namespace Alcove.App;

/// <summary>How pages send the user somewhere else without knowing each other.</summary>
internal interface INavigator
{
    void ShowHome();
    void ShowLibrary();
    void OpenGame(Guid id);
    void EditGame(Guid id);
    void AddGames();
    void ShowRecap();
    void ShowWhatsNew();
    void ShowGenre(string genre);
    void ShowCollection(string collection);
    void ShowScreenshots(IReadOnlyList<string> screenshots, int first);
    void ShowTrailers(IReadOnlyList<Trailer> trailers, int first);
    void Say(string message);
    void GoBack();

    /// <summary>Reads the stores again and shows what changed.</summary>
    Task RefreshLibraryAsync(CancellationToken cancellation = default);
}
