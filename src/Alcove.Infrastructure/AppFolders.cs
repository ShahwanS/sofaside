namespace Alcove.Infrastructure;

/// <summary>Where Alcove keeps its files. Everything lives in one folder, so moving or deleting it is simple.</summary>
public sealed record AppFolders(string Data)
{
    /// <summary>Next to the program, unless <c>--data folder</c> says otherwise.</summary>
    public static AppFolders FromArguments(IReadOnlyList<string> arguments)
    {
        var folder = arguments.SkipWhile(argument => argument != "--data").ElementAtOrDefault(1)
            ?? Path.Combine(AppContext.BaseDirectory, "data");
        return new AppFolders(Path.GetFullPath(folder));
    }

    public string Database => Path.Combine(Data, "alcove.db");
    public string Backups => Path.Combine(Data, "backups");
    public string Artwork => Path.Combine(Data, "art");
    public string WebPlayer => Path.Combine(Data, "web");
    public string StorePages => Path.Combine(Data, "pages");

    public string LogFile(string program) => Path.Combine(Data, program + ".log");
}
