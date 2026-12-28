namespace Alcove.Infrastructure.Updates;

/// <summary>
/// Puts new files in the place of old ones, all of them or none. The old ones step aside first and come back when
/// anything goes wrong. Files that the new version doesn't have, such as the user's data, are left alone.
/// </summary>
public static class FileReplacement
{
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
        }
        catch
        {
            done.ForEach(PutBack);
            throw;
        }

        foreach (var (path, _) in done.Where(file => file.HadOld))
        {
            File.Delete(path + Aside);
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
