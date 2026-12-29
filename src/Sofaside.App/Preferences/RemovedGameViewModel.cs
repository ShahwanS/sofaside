using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.Preferences;

internal sealed record RemovedGameViewModel(string Name, IRelayCommand PutBackCommand);
