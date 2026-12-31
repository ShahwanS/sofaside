using Sofaside.App.Controls;

namespace Sofaside.App.Shelves;

/// <summary>One store's games on the library page.</summary>
internal sealed record StoreShelfViewModel(string Name, ReorderableList<GameCardViewModel> Games)
{
    public int Count => Games.Count;

    /// <summary>Equal for shelves that look and behave the same.</summary>
    public string Look { get; } = string.Join(
        '\n', Games.Select(card => $"{card.Look} {card.IsDimmed}").Prepend($"{Name} {Games.CanReorder}"));
}
