using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Shell;

/// <summary>Screenshots at full size, one at a time.</summary>
internal sealed partial class ScreenshotViewModel(IReadOnlyList<string> screenshots, int first) : ObservableObject
{
    private int _index = Math.Max(0, first);

    public string Address => screenshots[_index];

    public string Position => $"{_index + 1} of {screenshots.Count}";

    [RelayCommand]
    private void Next() => Step(1);

    [RelayCommand]
    private void Previous() => Step(-1);

    private void Step(int by)
    {
        _index = (_index + by + screenshots.Count) % screenshots.Count;
        OnPropertyChanged(nameof(Address));
        OnPropertyChanged(nameof(Position));
    }
}
