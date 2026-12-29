using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.WhatsNew;

/// <summary>Opens once after an update, and from Settings at any time.</summary>
internal sealed partial class WhatsNewViewModel(INavigator navigator) : PageViewModel
{
    public string Title { get; } = ReleaseNotes.All[0].Title;

    public IReadOnlyList<ReleaseNote> Notes { get; } = ReleaseNotes.All[0].Notes;

    [RelayCommand]
    private void Close() => navigator.GoBack();
}
