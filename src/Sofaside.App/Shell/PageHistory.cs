namespace Sofaside.App.Shell;

/// <summary>The pages someone came through, for the way back.</summary>
internal sealed class PageHistory
{
    private readonly Stack<PageViewModel> _pages = new();

    public bool IsEmpty => _pages.Count == 0;

    public void Add(PageViewModel page) => _pages.Push(page);

    public PageViewModel? Leave() => _pages.TryPop(out var page) ? page : null;

    public void Clear() => _pages.Clear();

    public void Replace(Func<PageViewModel, PageViewModel> change)
    {
        var pages = _pages.Reverse().Select(change).ToList();
        _pages.Clear();
        pages.ForEach(_pages.Push);
    }
}
