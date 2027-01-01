using System.Collections.ObjectModel;

namespace Sofaside.App.Controls;

/// <summary>A list for the screen that the user can rearrange.</summary>
/// <param name="items">The items to start with.</param>
/// <param name="onReordered">Saves the new order.</param>
internal sealed class ReorderableList<T>(IEnumerable<T> items, Action<IReadOnlyList<T>> onReordered)
    : ObservableCollection<T>(items), IReorderable
{
    public void Commit() => onReordered(this);
}
