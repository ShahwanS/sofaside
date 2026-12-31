using Sofaside.Core.Games;

namespace Sofaside.App;

/// <summary>How pages send the user somewhere else without knowing each other.</summary>
internal interface INavigator
{
    void ShowHome();
    void ShowLibrary();
    void OpenGame(Guid id);
    void EditGame(Guid id);

    /// <summary>Takes a game out of the library and leaves its files alone. Settings can put it back.</summary>
    void RemoveGame(Guid id);

    void AddGames();
    void ShowWhatsNew();
    void ShowGenre(string genre);
    void ShowCollection(string collection);
    void ShowScreenshots(IReadOnlyList<string> screenshots, int first);
    void ShowTrailers(IReadOnlyList<Trailer> trailers, int first);
    void Say(string message);

    /// <summary>Shows the question over the page until it is answered.</summary>
    void Ask(Question question);

    void GoBack();

    /// <summary>Reads the stores again and shows what changed.</summary>
    Task RefreshLibraryAsync(CancellationToken cancellation = default);
}
