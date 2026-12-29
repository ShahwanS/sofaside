using System.Collections.ObjectModel;

namespace Sofaside.App.Controls;

/// <summary>A list for the screen that the user can rearrange.</summary>
/// <param name="items">The items to start with.</param>
/// <param name="canReorder">Whether dragging makes sense, for example not while sorted by hours.</param>
/// <param name="onReordered">Saves the new order.</param>
internal sealed class ReorderableList<T>(IEnumerable<T> items, bool canReorder, Action<IReadOnlyList<T>> onReordered)
    : ObservableCollection<T>(items), IReorderable
{
    public bool CanReorder => canReorder;

    public void Commit() => onReordered(this);
}
