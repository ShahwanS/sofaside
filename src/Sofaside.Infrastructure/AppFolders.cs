namespace Sofaside.Infrastructure;

/// <summary>Where Sofaside keeps its files. It all lives in one folder, so moving or deleting it is simple.</summary>
public sealed record AppFolders(string Data)
{
    /// <summary>Next to the program, unless <c>--data folder</c> says otherwise.</summary>
    public static AppFolders FromArguments(IReadOnlyList<string> arguments)
    {
        var folder = arguments.SkipWhile(argument => argument != "--data").ElementAtOrDefault(1)
            ?? NextTo(AppContext.BaseDirectory);
        return new AppFolders(Path.GetFullPath(folder));
    }

    /// <summary>Programs may not write to their own folder in Program Files, so the data goes to the user's.</summary>
    internal static string NextTo(string programFolder)
    {
        var folder = Path.Combine(programFolder, "data");
        try
        {
            Directory.CreateDirectory(folder);
            using var probe = new FileStream(
                Path.Combine(folder, ".write-test"), FileMode.Create, FileAccess.Write, FileShare.None, 1,
                FileOptions.DeleteOnClose);
            return folder;
        }
        catch (UnauthorizedAccessException)
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sofaside");
        }
    }

    public string Database => Path.Combine(Data, "sofaside.db");
    public string Backups => Path.Combine(Data, "backups");
    public string Artwork => Path.Combine(Data, "art");
    public string SmallArtwork => Path.Combine(Data, "art-small");
    public string WebPlayer => Path.Combine(Data, "web");
    public string SignInBrowser => Path.Combine(Data, "sign-in");
    public string SignInKeys => Path.Combine(Data, "keys");
    public string Catalogue => Path.Combine(Data, "catalogue");
    public string Updates => Path.Combine(Data, "update");
    public string StorePages => Path.Combine(Data, "pages");

    public string LogFile(string program) => Path.Combine(Data, program + ".log");
}
