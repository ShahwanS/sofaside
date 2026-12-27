using System.Globalization;

namespace Shelf.Infrastructure.Database;

/// <summary>Keeps one copy of the database per day, for the last few days.</summary>
public sealed class Backups(ShelfDatabase database, string folder)
{
    private const int Kept = 7;
    private const string Pattern = "shelf-*.db";

    private readonly Lock _oneAtATime = new();

    public string Folder => folder;

    /// <summary>Makes today's copy unless there already is one.</summary>
    public void KeepDaily(DateOnly today)
    {
        // The window makes one when it opens, and the settings page can ask for one at the same moment.
        using var _ = _oneAtATime.EnterScope();
        var path = Path.Combine(folder, $"shelf-{today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.db");
        if (File.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(folder);

        // Copy under another name first, so an interrupted copy is never mistaken for a backup.
        var unfinished = path + ".part";
        File.Delete(unfinished);
        database.CopyTo(unfinished);
        File.Move(unfinished, path);

        foreach (var old in Directory.GetFiles(folder, Pattern).Order(StringComparer.Ordinal).SkipLast(Kept))
        {
            File.Delete(old);
        }
    }
}
