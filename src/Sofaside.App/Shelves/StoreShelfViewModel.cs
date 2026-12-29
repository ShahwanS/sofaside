using Sofaside.App.Controls;

namespace Sofaside.App.Shelves;

/// <summary>One store's games on the library page.</summary>
internal sealed record StoreShelfViewModel(string Name, ReorderableList<GameCardViewModel> Games)
{
    public int Count => Games.Count;
}
