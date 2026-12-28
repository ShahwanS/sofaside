using System.Globalization;
using Alcove.App.Controls;
using Alcove.App.Pictures;
using Alcove.App.Startup;
using Alcove.Core.Recaps;
using Alcove.Core.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Recaps;

/// <summary>A name below one of the most played games.</summary>
internal sealed record RankedGame(string Name, string Hours, double X, double Width);

/// <summary>A genre's name, larger the longer it was played.</summary>
internal sealed record SizedGenre(string Name, double Size);

/// <summary>A weekday's bar.</summary>
internal sealed record WeekdayBar(string Day, double Height, bool IsHighest);

/// <summary>The year, or everything so far, in a few scenes. The page turns them by itself, or the user does.</summary>
internal sealed partial class RecapViewModel : PageViewModel
{
    private const int MostGenres = 5;
    private const double BarHeight = 190;
    private readonly YearRecap _recap;
    private readonly RecapStaging _staging;
    private readonly INavigator _navigator;

    public RecapViewModel(YearRecap recap, AppServices services, INavigator navigator)
    {
        _recap = recap;
        _staging = new RecapStaging(recap);
        _navigator = navigator;
        SignInHint = services.Accounts.SignedOut is { Count: > 0 } stores
            ? $"Is something missing? Sign in to {Wording.List(stores)} in Settings, so all your games there count."
            : null;
        Scenes = ListScenes().ToList();
        Arrangement = _staging.Arrange(Scene);
        _ = FindBackgroundAsync(services);
    }

    public IReadOnlyList<RecapScene> Scenes { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Scene), nameof(IsLast))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(PreviousCommand))]
    public partial int Position { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CoverPlacement> Arrangement { get; private set; }

    /// <summary>Behind the favourite game, once its store page is known.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string?>? Background { get; private set; }

    public RecapScene Scene => Scenes[Position];

    public bool IsLast => Position == Scenes.Count - 1;

    public IReadOnlyList<CoverTile> Tiles => _staging.Tiles;

    /// <summary>What the covers write. A year needs no explanation.</summary>
    public string? OpeningText => _recap.HasYearsHours ? null : "hours you've spent in games";

    /// <summary>The covers already write the hours when those aren't the year's, so then this tells the days.</summary>
    public double Total => TellsDays ? Math.Floor(_recap.Total.TotalDays) : _recap.Total.TotalHours;

    public string TotalText => (TellsDays ? "full days and nights" : "hours")
        + $" in {_recap.Games.Count} games."
        + (_recap.Waiting > 0 ? $" {_recap.Waiting} more waiting to be played." : "");

    /// <summary>Only for someone who could see more games here.</summary>
    public string? SignInHint { get; }

    public IReadOnlyList<RankedGame> TopGames => _recap.Games
        .Zip(_staging.Ranks, (game, place) =>
            new RankedGame(game.Game.Name, Wording.PlayTime(game.Played), place.X, place.Width))
        .ToList();

    public string Favourite => _recap.Games[0].Game.Name;

    public string FavouriteHours => Wording.PlayTime(_recap.Games[0].Played);

    public string FavouriteShare => (_recap.Games[0].Played / _recap.Total) switch
    {
        >= 0.5 => "More than all your other games together.",
        var share => string.Create(CultureInfo.InvariantCulture, $"{share:0%} of your time."),
    };

    public IReadOnlyList<SizedGenre> Genres => _recap.Genres.Take(MostGenres)
        .Select(genre => new SizedGenre(genre.Name, 38 + (62 * (genre.Played / _recap.Genres[0].Played))))
        .ToList();

    public string FavouriteDay => _recap.Rhythm is { } rhythm
        ? $"{DayName(IndexOfHighest(rhythm.Weekdays))} is your day"
        : "";

    public IReadOnlyList<WeekdayBar> Weekdays => _recap.Rhythm is not { } rhythm ? [] : rhythm.Weekdays
        .Select((played, day) => new WeekdayBar(
            DayName(day)[..3],
            Math.Max(4, BarHeight * (played / rhythm.Weekdays.Max())),
            day == IndexOfHighest(rhythm.Weekdays)))
        .ToList();

    public string LongestSitting => _recap.Rhythm is not { } rhythm ? "" : string.Create(
        CultureInfo.InvariantCulture,
        $"Your longest sitting was {Wording.PlayTime(rhythm.Longest.Played)} of {rhythm.LongestGame.Name}, "
        + $"on {rhythm.Longest.StartedAt.LocalDateTime:d MMMM}.");

    public string? TopGenre => _recap.Genres.Count > 0 ? $"Favourite genre: {_recap.Genres[0].Name}" : null;

    public string PictureName => _recap.HasYearsHours ? $"Alcove {_recap.Year}.png" : "Alcove.png";

    [RelayCommand(CanExecute = nameof(CanGoOn))]
    private void Next() => GoTo(Position + 1);

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Previous() => GoTo(Position - 1);

    [RelayCommand]
    private void WatchAgain() => GoTo(0);

    public void Say(string message) => _navigator.Say(message);

    private bool TellsDays => !_recap.HasYearsHours && _recap.Total.TotalDays >= 2;

    private bool CanGoOn => !IsLast;

    private bool CanGoBack => Position > 0;

    private void GoTo(int position)
    {
        Position = position;
        Arrangement = _staging.Arrange(Scene);
    }

    /// <summary>A scene without enough to tell is left out.</summary>
    private IEnumerable<RecapScene> ListScenes() => Enum.GetValues<RecapScene>().Where(scene => scene switch
    {
        RecapScene.Genres => _recap.Genres.Count > 1,
        RecapScene.Rhythm => _recap.Rhythm is not null,
        _ => true,
    });

    private async Task FindBackgroundAsync(AppServices services)
    {
        var game = _recap.Games[0].Game;
        Background = ArtworkSources.Wide(game, await services.FindStorePageAsync(game));
    }

    private static int IndexOfHighest(IReadOnlyList<TimeSpan> days) => days.ToList().IndexOf(days.Max());

    private static string DayName(int fromMonday) =>
        CultureInfo.InvariantCulture.DateTimeFormat.DayNames[(fromMonday + 1) % 7];
}
