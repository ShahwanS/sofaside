using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Preferences;

internal sealed record HiddenGameViewModel(string Name, IRelayCommand ShowAgainCommand);
