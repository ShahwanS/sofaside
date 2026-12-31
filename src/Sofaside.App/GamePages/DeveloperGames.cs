using Sofaside.App.Home;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Text;

namespace Sofaside.App.GamePages;

/// <summary>What else a developer made: first the user's own games, then those on Steam they don't have.</summary>
internal static class DeveloperGames
{
    /// <param name="services">The app's parts.</param>
    /// <param name="navigator">Opens pages.</param>
    /// <param name="game">The game whose page this is for.</param>
    /// <param name="developer">The way Steam writes it, if Steam knows the game: it only finds the exact name.</param>
    public static async Task<IReadOnlyList<CardViewModel>> FindAsync(
        AppServices services, INavigator navigator, Game game, string developer)
    {
        var onSteam = await services.Facts.FindGamesByAsync(developer);
        var titles = onSteam.Select(wish => TitleOf(wish.Name)).ToHashSet();
        var shown = new HashSet<string> { TitleOf(game.Name) };
        var owned = services.Library.Entries
            .Where(entry => titles.Contains(TitleOf(entry.Game.Name)) || IsBy(entry.Game, developer))
            .OrderByDescending(entry => entry.Played)
            .Where(entry => shown.Add(TitleOf(entry.Game.Name)))
            .Select(entry => new GameCardViewModel(entry, Wording.PlayTime(entry), navigator))
            .ToList();

        // Whoever took a game out of the library doesn't want it offered again.
        shown.UnionWith(services.Library.HiddenGames.Select(hidden => TitleOf(hidden.Name)));
        var others = onSteam
            .Where(wish => shown.Add(TitleOf(wish.Name)))
            .Select(wish => new WishCardViewModel(wish, services.Launcher, navigator));
        return [.. owned, .. others];
    }

    private static string TitleOf(string name) => TitleMatcher.WithoutEdition(name);

    private static bool IsBy(Game game, string developer) =>
        game.Facts.Developers.Contains(developer, StringComparer.OrdinalIgnoreCase);
}
