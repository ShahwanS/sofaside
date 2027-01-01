using System.Globalization;
using Sofaside.Core.Hours;
using Sofaside.Core.Text;

namespace Sofaside.App.GamePages;

/// <summary>One bar in the chart of the last two weeks.</summary>
internal sealed record DayViewModel(double Height, bool IsPlayed, string Description)
{
    private const int DaysShown = 14;
    private const double ShortestBar = 4;
    private const double TallestBar = 60;

    /// <summary>The first day of a chart that ends today.</summary>
    public static DateTime FirstBefore(DateTime today) => today.AddDays(1 - DaysShown);

    /// <param name="sessions">At least one, none older than the first day.</param>
    /// <param name="today">The last day.</param>
    public static IReadOnlyList<DayViewModel> Chart(IReadOnlyList<PlaySession> sessions, DateTime today)
    {
        var perDay = sessions
            .GroupBy(session => session.StartedAt.LocalDateTime.Date)
            .ToDictionary(day => day.Key, day => TimeSpan.FromSeconds(day.Sum(s => s.Played.TotalSeconds)));
        var longest = perDay.Values.Max();
        return Enumerable.Range(0, DaysShown)
            .Select(offset => FirstBefore(today).AddDays(offset))
            .Select(day => ToBar(day, perDay.GetValueOrDefault(day), longest))
            .ToList();
    }

    private static DayViewModel ToBar(DateTime day, TimeSpan played, TimeSpan longest)
    {
        var description = played > TimeSpan.Zero ? Wording.PlayTime(played) : "not played";
        return new DayViewModel(
            ShortestBar + (TallestBar * (played / longest)),
            played > TimeSpan.Zero,
            $"{day.ToString("ddd d MMM", CultureInfo.InvariantCulture)}: {description}");
    }
}
