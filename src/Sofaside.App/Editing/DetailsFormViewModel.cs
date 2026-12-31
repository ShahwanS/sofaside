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

    private readonly DetailFieldViewModel _released;
    private readonly DetailFieldViewModel _series;
    private readonly DetailFieldViewModel _genres;
    private readonly DetailFieldViewModel _developers;
    private readonly DetailFieldViewModel _publishers;
    private readonly DetailFieldViewModel _critics;
    private readonly DetailFieldViewModel _players;

    public DetailsFormViewModel(Game game)
    {
        var storeDecides = game.Store != StoreId.Manual;
        Explanation = storeDecides
            ? "What the store says can't be changed. You can fill in what it leaves out."
            : "Leave a field empty to use what Sofaside finds online.";
        _released = Field("Released", "Year-month-day");
        _series = Field("Series", "Separate with semicolons");
        _genres = Field("Genres", "Separate with commas");
        _developers = Field("Made by", "Separate with semicolons");
        _publishers = Field("Published by", "Separate with semicolons");
        _critics = Field("Critics' score", "0 to 100");
        _players = Field("Players' score", "0 to 100");
        Description = Field("Description", "Start a heading with # and a bullet with -");

        UseOriginal(game.Details);
        foreach (var (field, text) in Fill(game.OwnDetails).Where(own => own.Text.Length > 0 && !own.Field.IsFixed))
        {
            field.Text = text;
        }

        DetailFieldViewModel Field(string label, string format) => new(label, format, storeDecides);
    }

    public string Explanation { get; }

    public IReadOnlyList<DetailFieldViewModel> Fields =>
        [_genres, _released, _developers, _publishers, _series, _critics, _players];

    public DetailFieldViewModel Description { get; }

    /// <summary>The store page may arrive after the form is open. What the user typed stays.</summary>
    public void UseOriginal(GameDetails original)
    {
        foreach (var (field, text) in Fill(original))
        {
            field.UseOriginal(text);
        }
    }

    /// <returns>Only what the user filled in, or what is wrong with it.</returns>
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
