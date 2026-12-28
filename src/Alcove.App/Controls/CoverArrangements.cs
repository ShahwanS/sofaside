using System.Windows;

namespace Alcove.App.Controls;

/// <summary>Ways for covers to stand together. Only arithmetic, so it can be tested without a window.</summary>
internal static class CoverArrangements
{
    private const double HeightPerWidth = 1.5;
    private const int GlyphWidth = 3;
    private const int GlyphHeight = 5;
    private const int BetweenCovers = 18;

    /// <summary>Digits of three by five cells, row by row.</summary>
    private static readonly string[] Glyphs =
    [
        "#######.##.####", ".#..#..#..#..#.", "###..#####..###", "###..####..####", "#.##.####..#..#",
        "####..###..####", "####..####.####", "###..#..#..#..#", "####.#####.####", "####.####..####",
    ];

    /// <summary>How many covers it takes to write a number.</summary>
    public static int CountFor(int number) => Cells(number).Count();

    /// <summary>Writes a number, with a cover for every cell.</summary>
    public static IReadOnlyList<CoverPlacement> Write(int number, Rect area)
    {
        const double gap = 0.09;
        var columns = (number.ToString("0", null).Length * (GlyphWidth + 1)) - 1;
        var width = Math.Min(
            area.Width / (columns + ((columns - 1) * gap)),
            area.Height / ((GlyphHeight * HeightPerWidth) + ((GlyphHeight - 1) * gap)));
        var stepX = width * (1 + gap);
        var stepY = width * (HeightPerWidth + gap);
        var left = area.X + ((area.Width - (columns * stepX) + (width * gap)) / 2);
        var top = area.Y + ((area.Height - (GlyphHeight * stepY) + (width * gap)) / 2);
        return Cells(number)
            .Select((cell, index) => new CoverPlacement(
                left + (cell.Column * stepX), top + (cell.Row * stepY), width, Delay: index * BetweenCovers))
            .ToList();
    }

    /// <summary>Side by side on one shelf, larger for a larger weight. Those that don't fit stay away.</summary>
    /// <param name="weights">For each cover, how much it counts. The largest first.</param>
    /// <param name="area">The covers stand on its lower edge.</param>
    public static IReadOnlyList<CoverPlacement> Shelve(IReadOnlyList<double> weights, Rect area)
    {
        const double gap = 10;
        const double narrowest = 44;
        const double flattening = 0.42;
        var tallest = area.Height / HeightPerWidth;
        var most = weights.Count > 0 ? Math.Max(weights[0], double.Epsilon) : 1;
        var widths = weights
            .Select(weight => Math.Max(narrowest, tallest * Math.Pow(weight / most, flattening)))
            .ToList();
        var fitting = 0;
        var used = -gap;
        while (fitting < widths.Count && used + gap + widths[fitting] <= area.Width)
        {
            used += gap + widths[fitting++];
        }

        var x = area.X + ((area.Width - used) / 2);
        var places = new List<CoverPlacement>();
        foreach (var (index, width) in widths.Index())
        {
            var isThere = index < fitting;
            places.Add(new CoverPlacement(
                isThere ? x : area.Right,
                area.Bottom - (width * HeightPerWidth),
                width,
                isThere ? 1 : 0,
                Delay: isThere ? index * BetweenCovers : 0));
            x += isThere ? width + gap : 0;
        }

        return places;
    }

    /// <summary>The first cover large, the others smaller beside it. The first one arrives last.</summary>
    public static IReadOnlyList<CoverPlacement> Rank(int count, Rect area)
    {
        const double gap = 26;
        const double smaller = 0.62;
        const int suspense = 380;
        var largest = Math.Min(
            area.Height / HeightPerWidth,
            (area.Width - (gap * (count - 1))) / (1 + (smaller * (count - 1))));
        var x = area.X;
        var places = new List<CoverPlacement>();
        for (var index = 0; index < count; index++)
        {
            var width = index == 0 ? largest : largest * smaller;
            places.Add(new CoverPlacement(
                x, area.Bottom - (width * HeightPerWidth), width, Delay: (count - 1 - index) * suspense));
            x += width + gap;
        }

        return places;
    }

    /// <summary>Overlapping like cards in a hand, the first in front.</summary>
    public static IReadOnlyList<CoverPlacement> Fan(int count, Rect area)
    {
        const double shrink = 0.86;
        var width = area.Height / HeightPerWidth;
        var step = count > 1 ? (area.Width - width) / (count - 1) : 0;
        return Enumerable.Range(0, count).Select(index =>
        {
            var size = width * Math.Pow(shrink, index);
            var y = area.Y + ((area.Height - (size * HeightPerWidth)) / 2);
            var x = area.X + (step * index) + ((width - size) / 2);
            return new CoverPlacement(x, y, size, Layer: count - index, Delay: index * 60);
        }).ToList();
    }

    private static IEnumerable<(int Column, int Row)> Cells(int number) => number.ToString("0", null)
        .SelectMany((digit, position) => Glyphs[digit - '0']
            .Select((cell, index) => (cell, index))
            .Where(pair => pair.cell == '#')
            .Select(pair => (
                (position * (GlyphWidth + 1)) + (pair.index % GlyphWidth), pair.index / GlyphWidth)));
}
