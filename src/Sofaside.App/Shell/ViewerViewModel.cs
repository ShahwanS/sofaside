using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.Shell;

/// <summary>Pictures or videos over the whole window, one at a time.</summary>
internal abstract partial class ViewerViewModel(int count, int first) : ObservableObject
{
    protected int Index { get; private set; } = Math.Max(0, first);

    public abstract string Address { get; }

    public virtual string Caption => $"{Index + 1} of {count}";

    [RelayCommand]
    private void Next() => Step(1);

    [RelayCommand]
    private void Previous() => Step(-1);

    private void Step(int by)
    {
        Index = (Index + by + count) % count;
        OnPropertyChanged(nameof(Address));
        OnPropertyChanged(nameof(Caption));
    }
}
