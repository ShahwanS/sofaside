using System.Windows.Input;

namespace Alcove.App.Adding;

/// <summary>A folder Alcove looks in for games.</summary>
internal sealed record GameFolderViewModel(string Path, ICommand RemoveCommand);
