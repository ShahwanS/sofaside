using System.Globalization;
using Sofaside.Core.Games;

namespace Sofaside.Core.Text;

/// <summary>Says times and dates the way a person would.</summary>
public static class Wording
{
    private const string NothingCounted = "No hours yet";

    /// <summary>Never claims that a game wasn't played when nobody can know.</summary>
    public static string PlayTime(LibraryEntry entry) =>
        entry.IsStarted || entry.IsNeverPlayed ? PlayTime(entry.Played) : NothingCounted;

    public static string LastPlayed(LibraryEntry entry, DateTimeOffset now) =>
        entry.LastPlayed is null && !entry.IsNeverPlayed ? NothingCounted : Ago(entry.LastPlayed, now);

    public static string PlayTime(TimeSpan played) => played switch
    {
        { TotalMinutes: < 1 } => "Not played yet",
        { TotalHours: < 1 } => $"{(int)played.TotalMinutes} min",
        { TotalHours: < 10 } => played.TotalHours.ToString("0.#", CultureInfo.InvariantCulture) + " hours",
        _ => Math.Round(played.TotalHours).ToString("N0", CultureInfo.InvariantCulture) + " hours",
    };

    /// <summary>How long a game has been open: "42 min" or "1 h 5 min".</summary>
    public static string Session(TimeSpan open) => open.TotalHours < 1
        ? $"{Math.Max(1, (int)open.TotalMinutes)} min"
        : $"{(int)open.TotalHours} h {open.Minutes} min";

    /// <summary>Only the number, the way someone would type it.</summary>
    public static string Hours(TimeSpan played) => played.TotalHours.ToString("0.#", CultureInfo.InvariantCulture);

    /// <returns>Null when it isn't a sensible number of hours. A comma works as well as a point.</returns>
    public static TimeSpan? ReadHours(string text)
    {
        const double most = 100_000;
        var number = text.Trim().Replace(',', '.');
        return double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var hours)
            && hours <= most ? TimeSpan.FromHours(hours) : null;
    }

    /// <summary>"Steam, Epic Games and GOG".</summary>
    public static string List(IReadOnlyList<string> names) => names.Count > 1
        ? $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}"
        : string.Concat(names);

    /// <summary>A moment in the near future.</summary>
    public static string Moment(DateTimeOffset moment, DateTimeOffset now)
    {
        var then = moment.LocalDateTime;
        var time = then.ToString("HH:mm", CultureInfo.InvariantCulture);
        return (then.Date - now.LocalDateTime.Date).Days switch
        {
            <= 0 => $"today {time}",
            1 => $"tomorrow {time}",
            < 7 => $"{then.ToString("dddd", CultureInfo.InvariantCulture)} {time}",
            _ => then.ToString("d MMMM", CultureInfo.InvariantCulture),
        };
    }

    public static string Ago(DateTimeOffset? moment, DateTimeOffset now)
    {
        if (moment is not { } then)
        {
            return "Never";
        }

        var days = (now.LocalDateTime.Date - then.LocalDateTime.Date).Days;
        return days switch
        {
            <= 0 => "Today",
            1 => "Yesterday",
            < 7 => $"{days} days ago",
            < 14 => "Last week",
            < 60 => $"{days / 7} weeks ago",
            < 365 => $"{days / 30} months ago",
            < 730 => "Over a year ago",
            _ => $"{days / 365} years ago",
        };
    }
}
