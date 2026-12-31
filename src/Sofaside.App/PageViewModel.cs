using CommunityToolkit.Mvvm.ComponentModel;

namespace Sofaside.App;

/// <summary>What every page has in common.</summary>
internal abstract partial class PageViewModel : ObservableObject
{
    /// <summary>Remembered here because a page's controls are rebuilt when the user comes back to it.</summary>
    [ObservableProperty]
    public partial double ScrollPosition { get; set; }

    /// <summary>Which of the page's buttons had focus, counted from the top. Only couch mode uses it.</summary>
    public int? FocusedButton { get; set; }

    /// <summary>The game that had focus. Long lists make buttons as needed, so counting them may mislead.</summary>
    public Guid? FocusedGame { get; set; }

    /// <summary>The page's play button, if it has one. It also shows how far an install is.</summary>
    public virtual PlayButtonViewModel? PlayButton => null;

    /// <summary>The library or the running games changed.</summary>
    public virtual void Refresh()
    {
    }
}
