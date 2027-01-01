using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.App;

/// <summary>The button that plays or installs a game, and says what the game is doing.</summary>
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
        PlayState.Installing => Describe("Installing", services.Installs.Find(Game)),
        PlayState.Updating => Describe("Updating", services.Installs.Find(Game)),
        _ when services.Launcher.UpdatesFirst(Game) => "Update",
        _ => "Play",
    };

    /// <summary>What else can be done now. Null when there is nothing.</summary>
    public string? OtherText => services.Launcher.StateOf(Game) switch
    {
        PlayState.Playing => services.Launcher.IsEnding(Game) ? "Ending…" : "End game",
        _ when services.Launcher.CanCancel(Game) => "Cancel",
        _ => null,
    };

    /// <summary>How long the game has been open. Null when it isn't running.</summary>
    public string? Session =>
        services.Launcher.SessionOf(Game) is { } open ? $"Playing for {Wording.Session(open)}" : null;

    public void Refresh()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(OtherText));
        OnPropertyChanged(nameof(Session));
    }

    private static string Describe(string doing, InstallProgress? install)
    {
        var word = install is { IsPaused: true } ? "Paused" : doing;
        return install?.Fraction is { } fraction ? $"{word} {Math.Floor(fraction * 100)}%" : $"{word}…";
    }

    [RelayCommand]
    private void PressOther()
    {
        if (services.Launcher.StateOf(Game) == PlayState.Playing)
        {
            navigator.Ask(new Question(
                $"End {Game.Name}?",
                "Anything you haven't saved is lost.",
                "End game",
                "Keep playing",
                () => _ = EndAsync()));
            return;
        }

        services.Launcher.Cancel(Game);
        navigator.Say($"{Game.Name} won't start by itself after the update.");
        Refresh();
    }

    private async Task EndAsync()
    {
        var ending = services.Launcher.EndAsync(Game);
        Refresh();
        navigator.Say(await ending);
        Refresh();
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
