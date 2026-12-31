namespace Sofaside.Infrastructure.Updates;

/// <summary>
/// Puts new files in the place of old ones, all of them or none. The old ones step aside first and come back when
/// anything goes wrong. Files that the new version doesn't have, such as the user's data, are left alone.
/// </summary>
public static class FileReplacement
{
    /// <summary>
    /// The installer notes there what it put in the folder. Removing Sofaside only deletes those, because someone may
    /// have put other things next to them.
    /// </summary>
    public const string InstalledFiles = "installed-files.txt";

    private const string Aside = ".before-update";

    /// <exception cref="IOException">Nothing was replaced, for example because the disk is full.</exception>
    /// <exception cref="UnauthorizedAccessException">Nothing was replaced: the folder can't be written to.</exception>
    public static void Run(string from, string to)
    {
        var done = new List<(string Path, bool HadOld)>();
        try
        {
            foreach (var source in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(to, Path.GetRelativePath(from, source));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var hadOld = File.Exists(target);
                if (hadOld)
                {
                    File.Move(target, target + Aside, overwrite: true);
                }

                done.Add((target, hadOld));
                File.Copy(source, target);
            }

            AddToList(Path.Combine(to, InstalledFiles), done.Select(file => Path.GetRelativePath(to, file.Path)));
        }
        catch
        {
            done.ForEach(PutBack);
            throw;
        }

        done.Where(file => file.HadOld).ToList().ForEach(file => DeleteIfUnused(file.Path + Aside));
    }

    /// <summary>A copy that came from the zip has no list, and doesn't need one.</summary>
    private static void AddToList(string list, IEnumerable<string> files)
    {
        if (File.Exists(list))
        {
            File.WriteAllLines(list, File.ReadAllLines(list).Union(files, StringComparer.OrdinalIgnoreCase));
        }
    }

    /// <summary>Removes old files that were still in use right after they were replaced.</summary>
    public static void CleanUp(string folder)
    {
        foreach (var old in Directory.EnumerateFiles(folder, "*" + Aside).ToList())
        {
            DeleteIfUnused(old);
        }
    }

    private static void DeleteIfUnused(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // Everything new is in place already. The next clean-up gets it.
        }
    }

    private static void PutBack((string Path, bool HadOld) file)
    {
        File.Delete(file.Path);
        if (file.HadOld)
        {
            File.Move(file.Path + Aside, file.Path);
        }
    }
}
