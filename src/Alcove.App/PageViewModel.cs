using CommunityToolkit.Mvvm.ComponentModel;

namespace Alcove.App;

/// <summary>What every page has in common.</summary>
internal abstract partial class PageViewModel : ObservableObject
{
    /// <summary>Remembered here because a page's controls are rebuilt when the user comes back to it.</summary>
    [ObservableProperty]
    public partial double ScrollPosition { get; set; }

    /// <summary>The library or the running games changed.</summary>
    public virtual void Refresh()
    {
    }
}
