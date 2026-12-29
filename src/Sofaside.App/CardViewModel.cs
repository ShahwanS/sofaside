using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App;

/// <summary>A cover with a name and one line below it, wherever it appears.</summary>
internal abstract partial class CardViewModel : ObservableObject
{
    public abstract string Name { get; }

    public abstract string Note { get; }

    public abstract IReadOnlyList<string?> Cover { get; }

    /// <summary>True when its picture is a wide banner instead of a cover.</summary>
    public virtual bool IsWide => false;

    /// <summary>Held back, as the library does for games that aren't installed.</summary>
    public virtual bool IsDimmed => false;

    /// <summary>Equal for two cards that look the same, so a page knows when to leave them alone.</summary>
    public abstract object Look { get; }

    [RelayCommand]
    protected abstract void Open();
}
