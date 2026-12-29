using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.Editing;

/// <summary>One of the user's collections, and whether the game being edited is in it.</summary>
internal sealed partial class CollectionChoiceViewModel(string name, bool isChosen) : ObservableObject
{
    public string Name => name;

    [ObservableProperty]
    public partial bool IsChosen { get; private set; } = isChosen;

    public void Choose() => IsChosen = true;

    [RelayCommand]
    private void Toggle() => IsChosen = !IsChosen;
}
