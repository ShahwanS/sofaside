using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.Updates;

/// <summary>Sofaside's own version, and how far the next one is. Settings and the top bar both show it.</summary>
internal sealed partial class UpdateViewModel : ObservableObject
{
    private readonly AppUpdates _updates;
    private readonly Action _restart;

    /// <param name="updates">The updates.</param>
    /// <param name="restart">Closes Sofaside and opens it again.</param>
    public UpdateViewModel(AppUpdates updates, Action restart)
    {
        (_updates, _restart) = (updates, restart);
        updates.Changed += (_, _) => Refresh();
    }

    public string Version { get; } = $"Sofaside {AppUpdates.Current}";

    public bool IsDownloading => _updates.State == UpdateState.Downloading;

    public bool IsReady => _updates.State == UpdateState.Ready;

    public double Progress => _updates.Progress;

    public string Status => _updates.State switch
    {
        UpdateState.Downloading => $"Getting version {_updates.Next}, {_updates.Progress:P0}",
        UpdateState.Ready => $"Version {_updates.Next} is ready. It's installed when you close Sofaside.",
        UpdateState.Failed => "Couldn't look for a new version. Sofaside tries again tomorrow.",
        _ => "New versions install themselves when you close Sofaside.",
    };

    public string Action => IsReady ? "Restart now" : "Look now";

    private void Refresh()
    {
        // An empty name means everything.
        OnPropertyChanged("");
        PressCommand.NotifyCanExecuteChanged();
    }

    private bool CanPress => !IsDownloading;

    [RelayCommand(CanExecute = nameof(CanPress))]
    private async Task PressAsync()
    {
        if (IsReady)
        {
            _restart();
            return;
        }

        await _updates.LookAsync(CancellationToken.None);
    }
}
