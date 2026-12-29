using System.Windows.Input;

namespace Sofaside.App.Adding;

/// <summary>A folder Sofaside looks in for games.</summary>
internal sealed record GameFolderViewModel(string Path, ICommand RemoveCommand);
