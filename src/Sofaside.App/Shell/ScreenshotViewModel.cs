namespace Sofaside.App.Shell;

/// <summary>Screenshots at full size.</summary>
internal sealed class ScreenshotViewModel(IReadOnlyList<string> screenshots, int first)
    : ViewerViewModel(screenshots.Count, first)
{
    public override string Address => screenshots[Index];
}
