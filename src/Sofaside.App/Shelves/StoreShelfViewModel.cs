using CommunityToolkit.Mvvm.ComponentModel;
using Sofaside.App.Controls;
using Sofaside.Core.Games;

namespace Sofaside.App.Shelves;

/// <summary>One store's games on the library page.</summary>
internal sealed partial class StoreShelfViewModel(
    string name, StoreId store, ReorderableList<GameCardViewModel> games) : ObservableObject
{
    public string Name => name;

    public StoreId Store => store;

    public ReorderableList<GameCardViewModel> Games => games;

    public int Count => games.Count;

    /// <summary>In the list, a store can be folded away until only its name is left.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; } = true;

    /// <summary>Equal for shelves that look the same.</summary>
    public string Look => string.Join(
        '\n', games.Select(card => $"{card.Look} {card.IsDimmed}").Prepend($"{name} {IsOpen}"));
}
