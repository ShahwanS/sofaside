using System.IO;
using Alcove.App.Pictures;
using Alcove.App.Startup;
using Alcove.Core.Games;
using Alcove.Core.Text;
using Alcove.Infrastructure.Processes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace Alcove.App.Editing;

/// <summary>Changes what the user can decide about a game. Nothing happens until they save.</summary>
internal sealed partial class EditGameViewModel : PageViewModel
{
    private const string PictureFiles = "Pictures (*.jpg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif";
    private const string Programs = "Programs (*.exe;*.bat;*.lnk)|*.exe;*.bat;*.lnk";
    private readonly AppServices _services;
    private readonly INavigator _navigator;
    private readonly Game _game;
    private readonly string _hoursBefore;
    private StorePage? _page;

    public EditGameViewModel(AppServices services, INavigator navigator, Game game)
    {
        _services = services;
        _navigator = navigator;
        _game = game;
        Name = game.Name;
        Options = game.ExtraOptions ?? "";
        Hours = _hoursBefore = Wording.Hours(services.Library.Find(game.Id)?.Played ?? TimeSpan.Zero);
        Pictures = game.OwnArtwork;
        Launch = game.Launch;
        Collections = services.Library.Collections()
            .Select(name => new CollectionChoiceViewModel(name, game.Collections.Contains(name)))
            .ToList();
        Details = new DetailsFormViewModel(game.OwnDetails, game.Details);
        _ = FindPageAsync();
    }

    public DetailsFormViewModel Details { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShowingBasics))]
    public partial bool IsShowingDetails { get; private set; }

    public bool IsShowingBasics => !IsShowingDetails;

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string Options { get; set; }

    /// <summary>For what was played before Alcove, or somewhere it couldn't see.</summary>
    [ObservableProperty]
    public partial string Hours { get; set; }

    [ObservableProperty]
    public partial string NewCollection { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<CollectionChoiceViewModel> Collections { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Cover), nameof(Background), nameof(HasOwnCover), nameof(HasOwnBackground))]
    public partial Artwork Pictures { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartsWith), nameof(TakesOptions), nameof(HasOwnProgram))]
    public partial LaunchTarget? Launch { get; private set; }

    public IReadOnlyList<string?> Cover => ArtworkSources.Cover(Draft);

    public IReadOnlyList<string?> Background => ArtworkSources.Wide(Draft, _page);

    public bool HasOwnCover => Pictures.Cover is not null;

    public bool HasOwnBackground => Pictures.Background is not null;

    public string StoreName => _services.Launcher.StoreName(_game.Store);

    public string StartsWith => Launch?.Path ?? StoreName;

    /// <summary>A game that isn't installed has nothing to start.</summary>
    public bool CanChooseProgram => _game.IsInstalled;

    /// <summary>Games added by hand have no store to go back to.</summary>
    public bool HasOwnProgram => Launch is not null && _game.Store != StoreId.Manual;

    public bool TakesOptions => _game.IsInstalled && _services.Launcher.TakesOptions(Draft);

    private Game Draft => _game with { OwnArtwork = Pictures, Launch = Launch };

    public void UseCover(string? path) => Pictures = Pictures with { Cover = path };

    public void UseBackground(string? path) => Pictures = Pictures with { Background = path };

    public void UseProgram(string path) => Launch = path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
        ? Shortcut.Read(path) ?? Launch
        : new LaunchTarget(path, WorkingFolder: Path.GetDirectoryName(path));

    private static string? Choose(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, DereferenceLinks = false };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private async Task FindPageAsync()
    {
        _page = await _services.FindStorePageAsync(_game);
        Details.UseOriginal(_game.Details.FillFrom(_page?.Details ?? GameDetails.Empty) with
        {
            Description = DescriptionText.Choose(
                _game.Details.Description, _page?.Details.Description, _page?.Summary),
        });
        OnPropertyChanged(nameof(Background));
    }

    [RelayCommand]
    private void ShowBasics() => IsShowingDetails = false;

    [RelayCommand]
    private void ShowDetails() => IsShowingDetails = true;

    [RelayCommand]
    private void ChooseCover() => UseCover(Choose("Choose a cover", PictureFiles) ?? Pictures.Cover);

    [RelayCommand]
    private void ChooseBackground() =>
        UseBackground(Choose("Choose a background", PictureFiles) ?? Pictures.Background);

    [RelayCommand]
    private void ResetCover() => UseCover(null);

    [RelayCommand]
    private void ResetBackground() => UseBackground(null);

    [RelayCommand]
    private void ChooseProgram()
    {
        if (Choose("Choose the program that starts the game", Programs) is { } path)
        {
            UseProgram(path);
        }
    }

    [RelayCommand]
    private void ResetProgram() => Launch = null;

    [RelayCommand]
    private void AddCollection()
    {
        var name = NewCollection.Trim();
        NewCollection = "";
        if (name.Length == 0)
        {
            return;
        }

        var known = Collections.FirstOrDefault(choice =>
            choice.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (known is not null)
        {
            known.Choose();
            return;
        }

        Collections = [.. Collections, new CollectionChoiceViewModel(name, isChosen: true)];
    }

    [RelayCommand]
    private void Save()
    {
        var name = Name.Trim();
        if (name.Length == 0)
        {
            _navigator.Say("A game needs a name.");
            return;
        }

        var (details, problem) = Details.Read();
        if (problem is not null)
        {
            _navigator.Say(problem);
            return;
        }

        var hours = Wording.ReadHours(Hours);
        if (hours is null)
        {
            _navigator.Say("Time played should be a number of hours, like 120.");
            return;
        }

        // Someone who typed a new collection and pressed Save expects it to count.
        AddCollection();
        try
        {
            var pictures = new Artwork(Keep(Pictures.Cover), Keep(Pictures.Background));
            var options = Options.Trim();
            _services.Library.Update(_game.Id, game => game with
            {
                Name = name,
                OwnDetails = details,
                OwnArtwork = pictures,

                // Its name is on it.
                Artwork = name == game.Name ? game.Artwork : game.Artwork with { Drawn = null },
                Launch = Launch,
                ExtraOptions = options.Length > 0 ? options : null,
                Collections = Collections.Where(choice => choice.IsChosen).Select(choice => choice.Name).ToList(),
            });
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            _services.Log.Write("Couldn't copy a picture", failure);
            _navigator.Say("Couldn't read that picture. Try another file.");
            return;
        }

        if (Hours.Trim() != _hoursBefore)
        {
            _services.Library.SetPlayed(_game.Id, hours.Value);
        }

        if (name != _game.Name)
        {
            // The better name may find a page that the old one didn't.
            _services.ForgetStorePage(_game);
        }

        _navigator.GoBack();
    }

    [RelayCommand]
    private void Cancel() => _navigator.GoBack();

    private string? Keep(string? picture) => picture is null ? null : _services.PictureFiles.Keep(picture);
}
