using Sofaside.Core.Games;

namespace Sofaside.Infrastructure.Processes;

/// <summary>Adds Sofaside to the Start menu.</summary>
/// <param name="menuFolder">Where the Start menu keeps its shortcuts.</param>
/// <param name="program">The program to start.</param>
public sealed class StartMenuShortcut(string menuFolder, string program)
{
    public static string DefaultFolder => Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    public string FilePath => Path.Combine(menuFolder, "Sofaside.lnk");

    public void Create() => Shortcut.Write(FilePath, new LaunchTarget(program), "All your games in one place");
}
