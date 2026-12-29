using Sofaside.Core.Stores;

namespace Sofaside.Stores.Manual;

/// <summary>A folder that may hold a game. Nothing is added to the library until the user agrees.</summary>
/// <param name="Folder">The game's own folder.</param>
/// <param name="Name">The folder's name, tidied up.</param>
/// <param name="Program">The program that most likely starts it.</param>
/// <param name="LooksLikeGame">True when it has files that only games have.</param>
public sealed record FolderGame(string Folder, string Name, string Program, bool LooksLikeGame)
{
    public FoundGame ToFoundGame() => ManualStore.FromProgram(Program) with { Name = Name, InstallFolder = Folder };
}
