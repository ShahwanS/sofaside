using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.GamePages;

namespace Sofaside.App.Shelves;

/// <summary>The library as a list, with the chosen game's page beside it.</summary>
internal sealed partial class LibraryViewModel
{
    /// <summary>Where the chosen game is in the list, so that its neighbour can take over when it is removed.</summary>
    private int _chosenRow;

    public bool IsList => _services.Settings.LibraryAsList;

    /// <summary>Null while the library shows covers, and when there are no games.</summary>
    [ObservableProperty]
    public partial GameViewModel? Chosen { get; private set; }

    public override PlayButtonViewModel? PlayButton => Chosen?.Play;

    public IReadOnlyList<StoreTabViewModel> StoreChoices => [_everything, .. Tabs];

    public string StoreName => _tab == _everything ? "All games" : _tab.Name;

    public void Choose(Guid id)
    {
        if (id != Chosen?.Id && _services.Library.Find(id) is { } entry)
        {
            Chosen = new GameViewModel(_services, _navigator, entry);
        }

        MarkChosen();
    }

    [RelayCommand]
    private void ToggleList()
    {
        _services.ChangeSettings(settings => settings with { LibraryAsList = !settings.LibraryAsList });
        ScrollPosition = 0;
        Fill();
        OnPropertyChanged(nameof(IsList));
    }

    /// <param name="isNarrowed">
    /// True when the user picked other games to see, so the page beside the list should be one of them.
    /// </param>
    private void UpdateChosen(bool isNarrowed)
    {
        if (!IsList)
        {
            Chosen = null;
            return;
        }

        var rows = Rows().ToList();
        var isGone = Chosen is null || _services.Library.Find(Chosen.Id) is not { Game.IsHidden: false };
        var isElsewhere = isNarrowed && rows.TrueForAll(row => row.Game.Id != Chosen?.Id);
        if (rows.Count > 0 && (isGone || isElsewhere))
        {
            Choose(rows[isNarrowed ? 0 : Math.Min(_chosenRow, rows.Count - 1)].Game.Id);
            return;
        }

        Chosen = isGone ? null : Chosen;
        MarkChosen();
    }

    private void MarkChosen()
    {
        foreach (var (index, row) in Rows().Index())
        {
            row.IsChosen = row.Game.Id == Chosen?.Id;
            _chosenRow = row.IsChosen ? index : _chosenRow;
        }
    }

    private IEnumerable<GameCardViewModel> Rows() => Shelves.SelectMany(shelf => shelf.Games);
}
