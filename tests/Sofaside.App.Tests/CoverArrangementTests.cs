using System.Windows;
using Sofaside.App.Controls;

namespace Sofaside.App.Tests;

public sealed class CoverArrangementTests
{
    private static readonly Rect Area = new(100, 50, 1000, 400);

    [Fact]
    public void On_the_shelf_more_hours_make_a_larger_cover_and_what_does_not_fit_stays_away()
    {
        var places = CoverArrangements.Shelve([.. Enumerable.Range(0, 60).Select(index => 500d / (index + 1))], Area);

        var there = places.Where(place => place.Opacity > 0).ToList();
        Assert.InRange(there.Count, 5, 59);
        Assert.Equal(there.OrderByDescending(place => place.Width), there);
        Assert.All(there, place => Assert.Equal(Area.Bottom, place.Y + (place.Width * 1.5), 3));
        Assert.All(there, place => Assert.InRange(place.X + place.Width, Area.Left, Area.Right + 0.01));
    }
}
