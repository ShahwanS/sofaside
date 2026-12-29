using System.Windows;

namespace Sofaside.App.Controls;

/// <summary>Where covers stand together. Only arithmetic, so it can be tested without a window.</summary>
internal static class CoverArrangements
{
    private const double HeightPerWidth = 1.5;
    private const int BetweenCovers = 18;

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

        var x = area.X;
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
}
