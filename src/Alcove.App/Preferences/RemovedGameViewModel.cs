using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Preferences;

internal sealed record RemovedGameViewModel(string Name, IRelayCommand PutBackCommand);
