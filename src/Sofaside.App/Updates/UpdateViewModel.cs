using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Updates;

/// <summary>Sofaside's own version, and how far the next one is. Settings and the top bar both show it.</summary>
internal sealed partial class UpdateViewModel : ObservableObject
{
    private readonly AppUpdates _updates;
    private readonly Func<SetupChoices?> _choices;
    private readonly Action _restart;

    /// <param name="updates">The updates.</param>
    /// <param name="choices">Whether they happen by themselves.</param>
    /// <param name="restart">Closes Sofaside and opens it again.</param>
    public UpdateViewModel(AppUpdates updates, Func<SetupChoices?> choices, Action restart)
    {
        (_updates, _choices, _restart) = (updates, choices, restart);
        updates.Changed += (_, _) => Refresh();
    }

    public string Version { get; } = $"Sofaside {AppUpdates.Current}";

    public bool IsAutomatic
    {
        get => _choices()?.UpdatesAutomatically == true;
        set
        {
            _choices()?.UpdatesAutomatically = value;
            Refresh();
            if (value && _updates.State == UpdateState.Available)
            {
                _ = _updates.GetAsync(CancellationToken.None);
            }
        }
    }

    public bool IsDownloading => _updates.State == UpdateState.Downloading;

    /// <summary>Whether the top bar has a button for it.</summary>
    public bool IsWaiting => _updates.State is UpdateState.Available or UpdateState.Ready;

    public double Progress => _updates.Progress;

    public string Status => _updates.State switch
    {
        UpdateState.Available => $"Version {_updates.Next} is out.",
        UpdateState.Downloading => $"Getting version {_updates.Next}, {_updates.Progress:P0}",
        UpdateState.Ready when _updates.NeedsPermission =>
            $"Version {_updates.Next} is ready. Windows asks for permission to install it.",
        UpdateState.Ready => $"Version {_updates.Next} is ready. It's installed when you close Sofaside.",
        UpdateState.Failed => "Couldn't get the newest version. Try again later.",
        _ when IsAutomatic => "New versions install themselves when you close Sofaside.",
        _ => "Sofaside tells you when there's a new version.",
    };

    public string Action => _updates.State switch
    {
        UpdateState.Available => "Update",
        UpdateState.Ready => "Restart to update",
        _ => "Look now",
    };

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
        switch (_updates.State)
        {
            case UpdateState.Ready:
                _restart();
                break;
            case UpdateState.Available:
                await _updates.GetAsync(CancellationToken.None);
                break;
            default:
                await _updates.LookAsync(IsAutomatic, CancellationToken.None);
                break;
        }
    }
}
