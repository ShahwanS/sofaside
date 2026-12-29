using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Sofaside.App.Pictures;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure.Processes;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Adding;

/// <summary>Adds games that don't come from a store: found in the user's folders, or picked by hand.</summary>
internal sealed partial class AddGamesViewModel : PageViewModel
{
    private readonly AppServices _services;
    private readonly INavigator _navigator;

    public AddGamesViewModel(AppServices services, INavigator navigator)
    {
        _services = services;
        _navigator = navigator;
        Folders = ListFolders();
        Refresh();
    }

    public ObservableCollection<FoundGameViewModel> Games { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<GameFolderViewModel> Folders { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message))]
    public partial bool IsLooking { get; private set; }

    public string AddText => Games.Count(game => game.IsChosen) switch
    {
        1 => "Add 1 game",
        var count => $"Add {count} games",
    };

    public bool HasChosen => Games.Any(game => game.IsChosen);

    public bool HasIgnored => _services.Settings.IgnoredFolders.Count > 0;

    /// <summary>Shown instead of a list.</summary>
    public string? Message => (IsLooking, Games.Count, Folders.Count) switch
    {
        (true, 0, _) => "Looking for games…",
        (_, > 0, _) => null,
        (_, _, 0) => "Choose the folder with your games, and Sofaside finds them. It keeps looking there for new ones.",
        _ => "No new games in these folders.",
    };

    /// <summary>Keeps the rows that are still there, with everything the user typed.</summary>
    public override void Refresh()
    {
        var found = _services.NewGames.Found;
        foreach (var gone in Games.Where(row => found.All(game => game.Folder != row.Folder)).ToList())
        {
            Games.Remove(gone);
        }

        foreach (var game in found.Where(game => Games.All(row => row.Folder != game.Folder))
            .OrderByDescending(game => game.LooksLikeGame)
            .ThenBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var row = new FoundGameViewModel(game, Ignore);
            row.PropertyChanged += (_, _) => ShowCounts();
            Games.Add(row);
        }

        ShowCounts();
    }

    [RelayCommand]
    private Task ChooseFolderAsync()
    {
        var dialog = new OpenFolderDialog { Title = "Choose the folder your games are in" };
        return dialog.ShowDialog() == true ? AddFolderAsync(dialog.FolderName) : Task.CompletedTask;
    }

    public Task AddFolderAsync(string folder) => ChangeFoldersAsync(folders =>
        folders.Contains(folder, StringComparer.OrdinalIgnoreCase) ? folders : [.. folders, folder]);

    [RelayCommand]
    private async Task AddChosenAsync()
    {
        var games = Games.Where(row => row.IsChosen).Select(row => row.Result.ToFoundGame()).ToList();
        if (games.Count > 0)
        {
            await AddAsync(games);
        }
    }

    [RelayCommand]
    private async Task ChooseProgramAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose the program or shortcut that starts the game",
            Filter = "Programs and shortcuts (*.exe;*.lnk)|*.exe;*.lnk",
            DereferenceLinks = false,
        };
        if (dialog.ShowDialog() == true)
        {
            await AddProgramAsync(dialog.FileName);
        }
    }

    internal async Task AddProgramAsync(string file)
    {
        if (!file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            await AddAsync([ManualStore.FromProgram(file)]);
        }
        else if (Shortcut.Read(file) is { } target)
        {
            await AddAsync([ManualStore.FromShortcut(file, target)]);
        }
        else
        {
            _navigator.Say("This shortcut doesn't start a program. Choose the game's program instead.");
        }
    }

    [RelayCommand]
    private async Task ShowIgnoredAsync()
    {
        _services.ChangeSettings(settings => settings with { IgnoredFolders = [] });
        await LookAsync();
    }

    private async Task AddAsync(List<FoundGame> games)
    {
        _services.Library.Apply(new StoreScan(StoreId.Manual, games, ListsAllInstalled: false));
        PutBack(games);
        _navigator.Say(games.Count == 1 ? $"Added {games[0].Name}." : $"Added {games.Count} games.");
        await LookAsync();
        await new MissingCovers(_services).FindAsync(CancellationToken.None);
    }

    /// <summary>Someone who adds a game they once removed wants to see it, under the name it has now.</summary>
    private void PutBack(List<FoundGame> games)
    {
        var added = games.ToDictionary(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase);
        foreach (var game in _services.Library.HiddenGames.Where(game => game.Store == StoreId.Manual))
        {
            if (added.TryGetValue(game.StoreGameId, out var found))
            {
                _services.Library.Update(game.Id, removed => removed.WithName(found.Name) with { IsHidden = false });
            }
        }
    }

    private void Ignore(FoundGameViewModel row)
    {
        _services.ChangeSettings(settings => settings with
        {
            IgnoredFolders = [.. settings.IgnoredFolders, row.Folder],
        });
        Games.Remove(row);
        ShowCounts();
    }

    private Task ChangeFoldersAsync(Func<IReadOnlyList<string>, IReadOnlyList<string>> change)
    {
        _services.ChangeSettings(settings => settings with { GameFolders = change(settings.GameFolders) });
        Folders = ListFolders();
        return LookAsync();
    }

    private async Task LookAsync()
    {
        IsLooking = true;
        try
        {
            await _services.NewGames.RefreshAsync(CancellationToken.None);
        }
        finally
        {
            IsLooking = false;
            Refresh();
        }
    }

    private List<GameFolderViewModel> ListFolders() => _services.Settings.GameFolders
        .Select(folder => new GameFolderViewModel(
            folder,
            new AsyncRelayCommand(() => ChangeFoldersAsync(folders => folders.Where(f => f != folder).ToList()))))
        .ToList();

    private void ShowCounts()
    {
        OnPropertyChanged(nameof(AddText));
        OnPropertyChanged(nameof(HasChosen));
        OnPropertyChanged(nameof(HasIgnored));
        OnPropertyChanged(nameof(Message));
    }
}
