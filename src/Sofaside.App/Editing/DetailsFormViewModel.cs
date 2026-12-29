using System.Globalization;
using Sofaside.Core.Games;
using Sofaside.Core.Text;

namespace Sofaside.App.Editing;

/// <summary>The descriptive facts of a game as text fields.</summary>
internal sealed class DetailsFormViewModel
{
    private const string DateFormat = "yyyy-MM-dd";

    // A company can have a comma in its name, as in "Capcom Co., Ltd."
    private const char BetweenGenres = ',';
    private const char BetweenNames = ';';

    private readonly DetailFieldViewModel _released = new("Released", "Year-month-day");
    private readonly DetailFieldViewModel _series = new("Series", "Separate with semicolons");
    private readonly DetailFieldViewModel _genres = new("Genres", "Separate with commas");
    private readonly DetailFieldViewModel _developers = new("Made by", "Separate with semicolons");
    private readonly DetailFieldViewModel _publishers = new("Published by", "Separate with semicolons");
    private readonly DetailFieldViewModel _critics = new("Critics' score", "0 to 100");
    private readonly DetailFieldViewModel _players = new("Players' score", "0 to 100");

    public DetailsFormViewModel(GameDetails own, GameDetails original)
    {
        UseOriginal(original);
        foreach (var (field, text) in Fill(own).Where(filled => filled.Text.Length > 0))
        {
            field.Text = text;
        }
    }

    public IReadOnlyList<DetailFieldViewModel> Fields =>
        [_genres, _released, _developers, _publishers, _series, _critics, _players];

    public DetailFieldViewModel Description { get; } =
        new("Description", "Start a heading with # and a bullet with -");

    /// <summary>The store page may arrive after the form is open. What the user typed stays.</summary>
    public void UseOriginal(GameDetails original)
    {
        foreach (var (field, text) in Fill(original))
        {
            field.UseOriginal(text);
        }
    }

    /// <returns>Only what the user changed, or what is wrong with it.</returns>
    public (GameDetails Own, string? Problem) Read()
    {
        var released = ReadDate(_released.Own);
        var critics = ReadScore(_critics.Own);
        var players = ReadScore(_players.Own);
        var problem = (_released.Own, _critics.Own, _players.Own) switch
        {
            (not null, _, _) when released is null => "The release date should look like 2018-06-15.",
            (_, not null, _) when critics is null => "The critics' score should be a number from 0 to 100.",
            (_, _, not null) when players is null => "The players' score should be a number from 0 to 100.",
            _ => null,
        };
        var own = new GameDetails
        {
            Released = released,
            Genres = Split(_genres.Own, BetweenGenres),
            Developers = Split(_developers.Own, BetweenNames),
            Publishers = Split(_publishers.Own, BetweenNames),
            Series = Split(_series.Own, BetweenNames),
            CriticScore = critics,
            CommunityScore = players,
            Description = Description.Own is { } text ? DescriptionText.ToHtml(text) : null,
        };
        return (own, problem);
    }

    private static DateOnly? ReadDate(string? text) =>
        DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    private static int? ReadScore(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var score) && score <= 100
            ? score
            : null;

    private static string[] Split(string? text, char separator) =>
        text?.Split(separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

    private IEnumerable<(DetailFieldViewModel Field, string Text)> Fill(GameDetails details) =>
    [
        (_released, details.Released?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? ""),
        (_genres, string.Join($"{BetweenGenres} ", details.Genres)),
        (_developers, string.Join($"{BetweenNames} ", details.Developers)),
        (_publishers, string.Join($"{BetweenNames} ", details.Publishers)),
        (_series, string.Join($"{BetweenNames} ", details.Series)),
        (_critics, details.CriticScore?.ToString(CultureInfo.InvariantCulture) ?? ""),
        (_players, details.CommunityScore?.ToString(CultureInfo.InvariantCulture) ?? ""),
        (Description, DescriptionText.FromHtml(details.Description)),
    ];
}
