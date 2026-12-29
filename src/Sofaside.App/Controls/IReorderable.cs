namespace Sofaside.App.Controls;

/// <summary>A list whose items the user may drag around.</summary>
internal interface IReorderable
{
    bool CanReorder { get; }
    void Move(int from, int to);

    /// <summary>Called once, when an item is dropped somewhere new.</summary>
    void Commit();
}
