using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Riot;

/// <summary>
/// Finds out whether Riot's client is updating a game. While it runs, it writes every step to its log. When a game
/// closes, it notes whether a newer version is waiting.
/// </summary>
/// <param name="metadataFolder">Holds one folder for each product.</param>
/// <param name="logFolder">Holds one log for each time the client was open.</param>
/// <param name="clock">Tells whether the client is still writing.</param>
public sealed partial class RiotUpdates(string metadataFolder, string logFolder, TimeProvider clock)
{
    /// <summary>A client that says nothing for this long was closed halfway.</summary>
    private static readonly TimeSpan LongestSilence = TimeSpan.FromMinutes(2);

    private readonly Dictionary<string, (string Status, double Percent)> _products = [];
    private string? _log;
    private long _position;
    private DateTimeOffset _lastWritten;

    public static RiotUpdates OnThisPc()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new RiotUpdates(
            Path.Combine(programData, "Riot Games", "Metadata"),
            Path.Combine(localData, "Riot Games", "Riot Client", "Logs", "Riot Client Logs"),
            TimeProvider.System);
    }

    /// <param name="products">Names like "league_of_legends.live".</param>
    public IReadOnlyList<InstallProgress> Find(IEnumerable<string> products)
    {
        ReadLog();
        return products.Select(Find).OfType<InstallProgress>().ToList();
    }

    /// <summary>The address of the files a game was last updated to. Riot has no other name for a version.</summary>
    public string? FindInstalled(string product)
    {
        var note = Path.Combine(metadataFolder, product, product + ".ok");
        return File.Exists(note) ? File.ReadLines(note).FirstOrDefault()?.Trim() : null;
    }

    private InstallProgress? Find(string product)
    {
        var (isNeeded, notedAt) = ReadNote(product);
        if (!_products.TryGetValue(product, out var log) || notedAt > _lastWritten)
        {
            return isNeeded ? Needed(product) : null;
        }

        var isWriting = clock.GetUtcNow() - _lastWritten < LongestSilence;
        return log.Status switch
        {
            "Updating" or "Repairing" or "DependencyUpdate" when isWriting => new InstallProgress(
                product, log.Percent > 0 ? Math.Min(1, log.Percent / 100) : null, false, InstallKind.Update),

            // Without a note, the client says this about every product it ever heard of.
            "OutOfDate" or "Updating" or "Repairing" or "DependencyUpdate" when notedAt is not null => Needed(product),
            _ => null,
        };
    }

    private static InstallProgress Needed(string product) => new(product, null, false, InstallKind.UpdateNeeded);

    private (bool IsNeeded, DateTimeOffset? At) ReadNote(string product)
    {
        var path = Path.Combine(metadataFolder, product, product + ".update-status.json");
        if (!File.Exists(path))
        {
            return (false, null);
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var isNeeded = document.RootElement.TryGetProperty("status", out var status)
                && (status.Flag("updateRequired") || status.Flag("updateAvailable"));
            return (isNeeded, File.GetLastWriteTimeUtc(path));
        }
        catch (JsonException)
        {
            // The client is writing it at this moment.
            return (false, null);
        }
    }

    /// <summary>Reads only what is new since the last time, because these logs grow to several megabytes.</summary>
    private void ReadLog()
    {
        var newest = Directory.Exists(logFolder)
            ? Directory.EnumerateFiles(logFolder, "*_Riot Client.log").Max(StringComparer.Ordinal)
            : null;
        if (newest != _log)
        {
            (_log, _position) = (newest, 0);
            _products.Clear();
            _lastWritten = newest is null ? default : File.GetLastWriteTimeUtc(newest);
        }

        if (newest is null)
        {
            return;
        }

        using var file = new FileStream(
            newest, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var text = new byte[file.Length - _position];
        file.Position = _position;
        file.ReadExactly(text);

        // The last line may still be only half written.
        var end = text.AsSpan().LastIndexOf((byte)'\n') + 1;
        if (end > 0 && _position > 0)
        {
            _lastWritten = clock.GetUtcNow();
        }

        _position += end;
        foreach (Match line in StatusLine().Matches(Encoding.UTF8.GetString(text, 0, end)))
        {
            _products[$"{line.Groups["name"].Value}.{line.Groups["version"].Value}"] = (
                line.Groups["status"].Value,
                double.Parse(line.Groups["percent"].Value, CultureInfo.InvariantCulture));
        }
    }

    [GeneratedRegex(
        @"PatchlineStatusUpdate: productId: (?<name>\w+), patchlineId: (?<version>\w+), "
        + @"status: (?<status>\w+), progress: (?<percent>\d+(\.\d+)?)")]
    private static partial Regex StatusLine();
}
