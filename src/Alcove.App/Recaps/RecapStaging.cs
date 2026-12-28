using System.Windows;
using Alcove.App.Controls;
using Alcove.App.Pictures;
using Alcove.Core.Recaps;

namespace Alcove.App.Recaps;

/// <summary>
/// Who stands where in each scene. There is one cover for every cell of the number's digits. With fewer games than that
/// some appear twice, and those only help to write it.
/// </summary>
internal sealed class RecapStaging
{
    public const double Width = 1440;
    public const double Height = 810;
    public const int TopSize = 5;
    private const int FanSize = 6;
    private const double CellWidth = 78;
    private const double FavouriteWidth = 300;

    private static readonly Rect OpeningArea = new(100, 96, 1240, 556);
    private static readonly Rect ShelfArea = new(72, 358, 1296, 294);
    private static readonly Rect RankArea = new(72, 178, 1296, 420);
    private static readonly Rect FanArea = new(800, 210, 568, 400);
    private static readonly Rect PosterArea = new(72, 130, 640, 400);

    private readonly YearRecap _recap;
    private readonly int _count;

    public RecapStaging(YearRecap recap)
    {
        _recap = recap;
        Number = recap.HasYearsHours ? recap.Year : (int)Math.Round(recap.Total.TotalHours);
        _count = CoverArrangements.CountFor(Number);
        Tiles = Enumerable.Range(0, _count)
            .Select(index => (Game: recap.Games[index % recap.Games.Count].Game, IsLarge: index < TopSize + FanSize))
            .Select(tile => new CoverTile(
                tile.Game.Name, ArtworkSources.Cover(tile.Game), tile.IsLarge ? FavouriteWidth : 2 * CellWidth))
            .ToList();
    }

    /// <summary>What the covers write: the year, or the hours when those aren't the year's.</summary>
    public int Number { get; }

    public IReadOnlyList<CoverTile> Tiles { get; }

    /// <summary>Where the most played games stand, so their names can go below them.</summary>
    public IReadOnlyList<CoverPlacement> Ranks =>
        CoverArrangements.Rank(Math.Min(TopSize, _recap.Games.Count), RankArea);

    public IReadOnlyList<CoverPlacement> Arrange(RecapScene scene) => scene switch
    {
        RecapScene.Opening => CoverArrangements.Write(Number, OpeningArea),
        RecapScene.Total => Fill(CoverArrangements.Shelve(
            _recap.Games.Take(_count).Select(game => game.Played.TotalHours).ToList(), ShelfArea)),
        RecapScene.TopGames => Fill(Ranks),
        RecapScene.Favourite => Only(0),
        RecapScene.Genres => ArrangeGenre(),
        RecapScene.Rhythm => Only(IndexOf(_recap.Rhythm!.LongestGame.Id)),
        _ => CoverArrangements.Write(Number, PosterArea),
    };

    /// <summary>The covers without a place in the scene step back and fade.</summary>
    private List<CoverPlacement> Fill(IReadOnlyList<CoverPlacement> places) =>
        [.. places, .. Enumerable.Repeat(Away, _count - places.Count)];

    private static CoverPlacement Away => new((Width - CellWidth) / 2, Height, CellWidth, Opacity: 0, Layer: -1);

    private List<CoverPlacement> Only(int wanted)
    {
        var place = new CoverPlacement(Width - 72 - FavouriteWidth, 190, FavouriteWidth, Layer: 1);
        return Enumerable.Range(0, _count).Select(index => index == wanted ? place : Away).ToList();
    }

    private List<CoverPlacement> ArrangeGenre()
    {
        var genre = _recap.Genres[0].Name;
        var members = _recap.Games.Take(_count).Index()
            .Where(game => game.Item.Game.Facts.Genres.Contains(genre, StringComparer.OrdinalIgnoreCase))
            .Select(game => game.Index)
            .Take(FanSize)
            .ToList();
        var fan = CoverArrangements.Fan(members.Count, FanArea);
        return Enumerable.Range(0, _count)
            .Select(index => members.IndexOf(index) is >= 0 and var place ? fan[place] : Away)
            .ToList();
    }

    /// <summary>-1 for a game too far down the list to have a cover on the stage.</summary>
    private int IndexOf(Guid id) =>
        _recap.Games.Take(_count).ToList().FindIndex(game => game.Game.Id == id);
}
