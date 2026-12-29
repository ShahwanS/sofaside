using System.Globalization;
using Sofaside.Core.Stores;

namespace Sofaside.Stores.Riot;

/// <summary>
/// Riot tells nobody how long someone played. League of Legends does keep a folder of logs for each of its latest
/// matches, named after the moment it began. The logs are written until it ends.
/// </summary>
internal static class LeagueMatches
{
    private const string NameFormat = "yyyy-MM-dd'T'HH-mm-ss";

    /// <summary>Longer than any match. Something else must have touched the file.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromHours(3);

    /// <returns>Null when there are no matches.</returns>
    public static PlayRecord? Read(string gameFolder)
    {
        var logs = new DirectoryInfo(Path.Combine(gameFolder, "Logs", "GameLogs"));
        if (!logs.Exists)
        {
            return null;
        }

        var matches = logs.EnumerateDirectories()
            .Select(ReadMatch)
            .OfType<(TimeSpan Length, DateTime End)>()
            .ToList();
        return matches.Count == 0
            ? null
            : new PlayRecord(
                TimeSpan.FromSeconds(matches.Sum(match => match.Length.TotalSeconds)),
                new DateTimeOffset(matches.Max(match => match.End)));
    }

    private static (TimeSpan Length, DateTime End)? ReadMatch(DirectoryInfo folder)
    {
        var log = folder.EnumerateFiles("*_r3dlog.txt").FirstOrDefault();
        if (log is null || !DateTime.TryParseExact(
            folder.Name, NameFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var start))
        {
            return null;
        }

        var length = log.LastWriteTime - start;
        return length > TimeSpan.Zero && length <= Longest ? (length, log.LastWriteTime) : null;
    }
}
