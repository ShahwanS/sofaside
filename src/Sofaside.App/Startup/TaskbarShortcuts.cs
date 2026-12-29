using System.IO;
using System.Windows;
using System.Windows.Shell;
using Sofaside.App.Playing;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Infrastructure;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Startup;

/// <summary>
/// The menu behind a right click on Sofaside in the taskbar: the games played last, and couch mode. Windows keeps it,
/// so it also works while Sofaside is closed.
/// </summary>
/// <param name="program">Sofaside's own program.</param>
/// <param name="options">What Sofaside always has to be started with.</param>
internal sealed class TaskbarShortcuts(string program, string options)
{
    private const int MostGames = 6;

    private readonly Dictionary<Guid, string> _icons = [];
    private IReadOnlyList<Game> _shown = [];

    public static IReadOnlyList<Game> Choose(IEnumerable<LibraryEntry> library) => library
        .Where(entry => entry.Game is { IsInstalled: true, IsSoftware: false } && entry.LastPlayed is not null)
        .OrderByDescending(entry => entry.LastPlayed)
        .Take(MostGames)
        .Select(entry => entry.Game)
        .ToList();

    public async Task UpdateAsync(IEnumerable<LibraryEntry> library)
    {
        var games = Choose(library);
        if (_shown.Count > 0 && games.Select(Look).SequenceEqual(_shown.Select(Look)))
        {
            return;
        }

        _shown = games;
        foreach (var game in games.Where(game => !_icons.ContainsKey(game.Id)))
        {
            _icons[game.Id] = await Task.Run(() => GamePrograms.Find(game) ?? program);
        }

        var menu = new JumpList();
        menu.JumpItems.AddRange(games.Select(game =>
            ToItem(game.Name, StartRequest.OptionToPlay(game.Id), "Play", _icons[game.Id])));
        menu.JumpItems.Add(ToItem("Couch mode", StartRequest.CouchOption, null, program));
        JumpList.SetJumpList(Application.Current, menu);

        static object Look(Game game) => (game.Id, game.Name);
    }

    private JumpTask ToItem(string title, string option, string? group, string icon) => new()
    {
        Title = title,
        ApplicationPath = program,
        Arguments = $"{options} {option}".Trim(),
        CustomCategory = group,
        IconResourcePath = icon,
    };

}
