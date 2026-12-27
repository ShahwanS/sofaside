using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shelf.App.Playing;
using Shelf.Core.Games;

namespace Shelf.App;

/// <summary>The button that plays or installs a game, and says when it is already running.</summary>
internal sealed partial class PlayButtonViewModel(Game game, GameLauncher launcher, INavigator navigator)
    : ObservableObject
{
    public string Text => launcher.StateOf(game) switch
    {
        PlayState.Playing => "Playing now",
        PlayState.Starting => "Starting…",
        PlayState.NotInstalled => "Install",
        _ => "Play",
    };

    public void Refresh() => OnPropertyChanged(nameof(Text));

    [RelayCommand]
    private void Press()
    {
        if (launcher.PlayOrInstall(game) is { } message)
        {
            navigator.Say(message);
        }

        Refresh();
    }
}
