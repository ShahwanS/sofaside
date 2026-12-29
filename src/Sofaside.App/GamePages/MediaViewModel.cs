using System.Windows.Input;

namespace Sofaside.App.GamePages;

/// <summary>A trailer or a screenshot in the strip on a game's page.</summary>
internal sealed record MediaViewModel(string Picture, string Name, bool IsTrailer, ICommand OpenCommand);
