using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.WhatsNew;

/// <summary>Opens once after an update, and from Settings at any time.</summary>
internal sealed partial class WhatsNewViewModel(INavigator navigator) : PageViewModel
{
    public string Title { get; } = $"New in Sofaside {ReleaseNotes.All[0].Version.ToString(2)}";

    public IReadOnlyList<ReleaseNote> Notes { get; } = ReleaseNotes.All[0].Notes;

    [RelayCommand]
    private void Close() => navigator.GoBack();
}
