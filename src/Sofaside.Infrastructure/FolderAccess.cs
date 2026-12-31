namespace Sofaside.Infrastructure;

/// <summary>Whether Sofaside may write somewhere without asking for an administrator.</summary>
public static class FolderAccess
{
    /// <summary>Tries it, because permissions are too complicated to work out. The folder is made if needed.</summary>
    /// <exception cref="IOException">The disk is full or gone.</exception>
    public static bool CanWrite(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            using var probe = new FileStream(
                Path.Combine(folder, ".write-test"), FileMode.Create, FileAccess.Write, FileShare.None, 1,
                FileOptions.DeleteOnClose);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>In Program Files. There the answer above depends on how Sofaside was started.</summary>
    internal static bool IsForEveryone(string folder) =>
        new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
            .Select(Environment.GetFolderPath)
            .Any(programs => programs.Length > 0
                && Path.GetFullPath(folder).StartsWith(programs + '\\', StringComparison.OrdinalIgnoreCase));
}
