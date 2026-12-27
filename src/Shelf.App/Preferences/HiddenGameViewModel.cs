using CommunityToolkit.Mvvm.Input;

namespace Shelf.App.Preferences;

internal sealed record HiddenGameViewModel(string Name, IRelayCommand ShowAgainCommand);
