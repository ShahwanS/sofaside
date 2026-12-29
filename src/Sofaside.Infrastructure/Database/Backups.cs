using System.Globalization;

namespace Sofaside.Infrastructure.Database;

/// <summary>Keeps one copy of the database per day, for the last few days.</summary>
public sealed class Backups(SofasideDatabase database, string folder)
{
    private const int Kept = 7;
    private const string Pattern = "sofaside-*.db";

    private readonly Lock _oneAtATime = new();

    public string Folder => folder;

    /// <summary>A chosen backup waits here until the next start, when nothing holds the old data in memory.</summary>
    private string Waiting => Path.Combine(folder, "restore-next.db");

    /// <returns>False when the file isn't a library this version can read.</returns>
    public bool TryRestoreAtNextStart(string file)
    {
        if (!SofasideDatabase.IsLibrary(file))
        {
            return false;
        }

        File.Copy(file, Waiting, overwrite: true);
        return true;
    }

    /// <summary>Puts a waiting backup in place. The data it replaces is kept as one more file.</summary>
    public void FinishRestore()
    {
        if (!File.Exists(Waiting))
        {
            return;
        }

        var replaced = Path.Combine(folder, "before-restore.db");
        File.Delete(replaced);
        database.CopyTo(replaced);
        database.ReplaceWith(Waiting);
        File.Delete(Waiting);
    }

    /// <summary>Makes today's copy unless there already is one.</summary>
    public void KeepDaily(DateOnly today)
    {
        // The window makes one when it opens, and the settings page can ask for one at the same moment.
        using var _ = _oneAtATime.EnterScope();
        var path = Path.Combine(folder, $"sofaside-{today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.db");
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
