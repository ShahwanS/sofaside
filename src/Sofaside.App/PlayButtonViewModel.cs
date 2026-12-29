using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.App;

/// <summary>The button that plays or installs a game, and says when it is already running.</summary>
internal sealed partial class PlayButtonViewModel(Guid id, AppServices services, INavigator navigator)
    : ObservableObject
{
    /// <summary>Looked up each time, because the user or a store may have changed the game since.</summary>
    private Game Game => services.Library.Find(id)!.Game;

    public string Text => services.Launcher.StateOf(Game) switch
    {
        PlayState.Playing => "Playing now",
        PlayState.Starting => "Starting…",
        PlayState.NotInstalled => "Install",
        PlayState.Installing => Describe(services.Installs.Find(Game)),
        _ => "Play",
    };

    public void Refresh() => OnPropertyChanged(nameof(Text));

    private static string Describe(InstallProgress? install)
    {
        var word = install is { IsPaused: true } ? "Paused" : "Installing";
        return install?.Fraction is { } fraction ? $"{word} {Math.Floor(fraction * 100)}%" : $"{word}…";
    }

    [RelayCommand]
    private void Press()
    {
        if (services.Launcher.PlayOrInstall(Game) is { } message)
        {
            navigator.Say(message);
        }

        Refresh();
    }
}
