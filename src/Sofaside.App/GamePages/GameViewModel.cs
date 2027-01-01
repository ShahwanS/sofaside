using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Pictures;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core.Discovery;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Core.Text;

namespace Sofaside.App.GamePages;

/// <summary>Everything about one game.</summary>
internal sealed partial class GameViewModel : PageViewModel
{
    private const int SimilarGames = 14;
    private const int DaysShown = 14;
    private const int FewestExtraLetters = 60;
    private const int TrailersShown = 3;
    private const double TallestBar = 60;
    private const string Metacritic = "Metacritic";
    private readonly AppServices _services;
    private readonly INavigator _navigator;
    private LibraryEntry _entry;

    public GameViewModel(AppServices services, INavigator navigator, LibraryEntry entry)
    {
        _services = services;
        _navigator = navigator;
        _entry = entry;
        Play = new PlayButtonViewModel(entry.Game.Id, services, navigator);
        Similar = FindSimilar();
        Details = entry.Game.Facts;
        LoadDays();
        _ = DescribeAsync();
    }

    public Guid Id => _entry.Game.Id;

    public string Name => _entry.Game.Name;

    public PlayButtonViewModel Play { get; }

    [ObservableProperty]
    public partial IReadOnlyList<GameCardViewModel> Similar { get; private set; }

    public IReadOnlyList<string?> Cover => ArtworkSources.Cover(_entry.Game);

    public string Played => Wording.PlayTime(_entry);

    public string PlayedLabel => _entry.IsStarted || _entry.IsNeverPlayed ? "Total time played" : "Counted from now on";

    /// <summary>Null when nobody knows.</summary>
    public string? LastPlayed => _entry switch
    {
        _ when _services.Launcher.StateOf(_entry.Game) == PlayState.Playing => "Right now",
        { LastPlayed: null, IsNeverPlayed: false } => null,
        _ => Wording.Ago(_entry.LastPlayed, DateTimeOffset.Now),
    };

    public IReadOnlyList<string> Collections => _entry.Game.Collections;

    public bool IsFavourite => _entry.Game.IsFavourite;

    public bool HasFolder => Directory.Exists(GameFolders.FolderOf(_entry.Game));

    public string Facts => string.Join("   ·   ", new[]
    {
        _services.Launcher.StoreName(_entry.Game.Store),
        Details.Released?.Year.ToString(CultureInfo.InvariantCulture),
        Details.Developers.FirstOrDefault(),
    }
        .Concat(Averages)
        .Append(_services.Launcher.NeedsUpdate(_entry.Game) && !_services.Launcher.UpdatesFirst(_entry.Game)
            ? "Update needed" : null)
        .OfType<string>());

    public string? MadeBy => Join(Details.Developers);

    public string? PublishedBy => Join(Details.Publishers);

    public string? Released => Details.Released?.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    public string? Series => Join(Details.Series);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Facts), nameof(MadeBy), nameof(PublishedBy), nameof(Released), nameof(Series))]
    public partial GameDetails Details { get; private set; }

    /// <summary>What sites that average critics say, each with its name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Facts))]
    public partial IReadOnlyList<string> Averages { get; private set; } = [];

    /// <summary>Single critics.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Review> Reviews { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MoreTitle))]
    public partial string? Developer { get; private set; }

    public string MoreTitle => $"More from {Developer}";

    [ObservableProperty]
    public partial IReadOnlyList<CardViewModel> MoreFromDeveloper { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string?>? Background { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<string?>? Logo { get; private set; }

    /// <summary>A few lines. The whole description takes its place, so the page never says things twice.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMoreToTell))]
    public partial string? Summary { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMoreToTell))]
    public partial IReadOnlyList<TextBlockContent> About { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsReading { get; private set; }

    public bool HasMoreToTell =>
        About.Sum(block => block.Text.Length) > (Summary?.Length ?? 0) + FewestExtraLetters;

    [ObservableProperty]
    public partial IReadOnlyList<MediaViewModel> Media { get; private set; } = [];

    /// <summary>For games without trailers of their own.</summary>
    [ObservableProperty]
    public partial bool CanSearchTrailers { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<DayViewModel> Days { get; private set; } = [];

    [ObservableProperty]
    public partial string? PlayedLately { get; private set; }

    public override PlayButtonViewModel PlayButton => Play;

    public override void Refresh()
    {
        var before = _entry.Game;
        _entry = _services.Library.Find(Id) ?? _entry;
        if (_entry.Game.Look != before.Look || _entry.Game.OwnDetails != before.OwnDetails)
        {
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(Cover));
            _ = DescribeAsync();
        }

        if (Similar.Any(card => _services.Library.Find(card.Game.Id) is not { Game.IsHidden: false }))
        {
            Similar = FindSimilar();
        }

        Play.Refresh();
        LoadDays();
        OnPropertyChanged(nameof(Played));
        OnPropertyChanged(nameof(PlayedLabel));
        OnPropertyChanged(nameof(LastPlayed));
        OnPropertyChanged(nameof(Facts));
        OnPropertyChanged(nameof(Collections));
    }

    private static string? Join(IReadOnlyList<string> names) =>
        names.Count > 0 ? string.Join(", ", names.Take(3)) : null;

    private async Task DescribeAsync()
    {
        var page = await _services.Facts.FindPageAsync(_entry.Game);
        var game = _entry.Game;
        Details = game.FactsWith(page?.Details ?? GameDetails.Empty);
        var own = game.OwnDetails.Description;
        var theirs = DescriptionText.Choose(game.Details.Description, page?.Details.Description, page?.Summary);
        var usesOwn = own is not null && (game.Store == StoreId.Manual || string.IsNullOrWhiteSpace(theirs));
        About = DescriptionParser.Parse(usesOwn ? own : theirs);
        Summary = !usesOwn && !string.IsNullOrWhiteSpace(page?.Summary)
            ? page.Summary
            : DescriptionText.BeginningOf(About);
        ShowMedia(page);
        Background = ArtworkSources.Wide(_entry.Game, page);
        Logo = ArtworkSources.Logo(_entry.Game, page);
        await Task.WhenAll(FindReviewsAsync(page), FindMoreAsync(page));
    }

    private async Task FindReviewsAsync(StorePage? page)
    {
        var reviews = page?.SteamAppId is { } id ? await _services.Facts.FindReviewsAsync(id) : [];
        var averages = reviews.Where(review => review.IsAverage)
            .Select(review => $"{review.Score.Split('/')[0]} on {review.Critic}");

        // Every score has to say whose it is, and Steam always means Metacritic's.
        Averages = (page?.Details.CriticScore, _entry.Game.OwnDetails.CriticScore) switch
        {
            ({ } score, _) => [$"{score} on {Metacritic}", .. averages.Where(text => !text.Contains(Metacritic))],
            (null, { } own) => [$"{own} from critics", .. averages],
            _ => averages.ToList(),
        };
        Reviews = reviews.Where(review => !review.IsAverage).ToList();
    }

    private async Task FindMoreAsync(StorePage? page)
    {
        if (Details.Developers.Count > 0)
        {
            Developer = Details.Developers[0];
            MoreFromDeveloper = await DeveloperGames.FindAsync(
                _services, _navigator, _entry.Game, page?.Details.Developers.FirstOrDefault() ?? Developer);
            Similar = FindSimilar();
        }
    }

    /// <summary>The first trailers, then the screenshots. The player itself goes through all trailers.</summary>
    private void ShowMedia(StorePage? page)
    {
        var trailers = _services.Settings.LookUpGamesOnline ? page?.Trailers ?? [] : [];
        var screenshots = page?.Screenshots ?? [];
        Media =
        [
            .. trailers.Take(TrailersShown).Select((trailer, index) => new MediaViewModel(
                trailer.Picture, trailer.Name, true, new RelayCommand(() => _navigator.ShowTrailers(trailers, index)))),
            .. screenshots.Select((address, index) => new MediaViewModel(
                address, "Screenshot", false, new RelayCommand(() => _navigator.ShowScreenshots(screenshots, index)))),
        ];
        CanSearchTrailers = trailers.Count == 0;
    }

    /// <summary>Without those that are in the row of the same developer.</summary>
    private List<GameCardViewModel> FindSimilar() =>
        Taste.Similar(_entry.Game, _services.Library.Entries, SimilarGames)
            .Where(similar => !MoreFromDeveloper.OfType<GameCardViewModel>().Any(c => c.Game.Id == similar.Game.Id))
            .Select(similar => new GameCardViewModel(similar, Wording.PlayTime(similar), _navigator))
            .ToList();

    private void LoadDays()
    {
        var today = DateTime.Today;
        var perDay = _services.Sessions.LoadSessions(Id, today.AddDays(1 - DaysShown))
            .GroupBy(session => session.StartedAt.LocalDateTime.Date)
            .ToDictionary(day => day.Key, day => TimeSpan.FromSeconds(day.Sum(s => s.Played.TotalSeconds)));
        if (perDay.Count == 0)
        {
            return;
        }

        var longest = perDay.Values.Max();
        PlayedLately = Wording.PlayTime(TimeSpan.FromSeconds(perDay.Values.Sum(played => played.TotalSeconds)));
        Days = Enumerable.Range(1 - DaysShown, DaysShown)
            .Select(offset => today.AddDays(offset))
            .Select(day => ToBar(day, perDay.GetValueOrDefault(day), longest))
            .ToList();
    }

    private static DayViewModel ToBar(DateTime day, TimeSpan played, TimeSpan longest)
    {
        var description = played > TimeSpan.Zero ? Wording.PlayTime(played) : "not played";
        return new DayViewModel(
            4 + (TallestBar * (played / longest)),
            played > TimeSpan.Zero,
            $"{day.ToString("ddd d MMM", CultureInfo.InvariantCulture)}: {description}");
    }

    [RelayCommand]
    private void ToggleFavourite()
    {
        _services.Library.Update(Id, game => game with { IsFavourite = !game.IsFavourite });
        _entry = _services.Library.Find(Id)!;
        OnPropertyChanged(nameof(IsFavourite));
    }

    [RelayCommand]
    private void ToggleReading() => IsReading = !IsReading;

    [RelayCommand]
    private void Remove() => _navigator.RemoveGame(Id);

    [RelayCommand]
    private void Edit() => _navigator.EditGame(Id);

    [RelayCommand]
    private void ShowCollection(string collection) => _navigator.ShowCollection(collection);

    [RelayCommand]
    private void ShowGenre(string genre) => _navigator.ShowGenre(genre);

    [RelayCommand]
    private void OpenFolder() => _services.Launcher.TryOpen(new LaunchTarget(GameFolders.FolderOf(_entry.Game)!));

    [RelayCommand]
    private void FindTrailers() => _services.Launcher.TryOpen(
        LaunchTarget.Link("https://www.youtube.com/results?search_query=", Name + " game trailer"));
}
