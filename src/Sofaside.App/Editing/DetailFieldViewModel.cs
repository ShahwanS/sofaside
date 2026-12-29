using CommunityToolkit.Mvvm.ComponentModel;

namespace Sofaside.App.Editing;

/// <summary>One detail as text. Empty means: use what the store says.</summary>
internal sealed partial class DetailFieldViewModel(string label, string? hint = null) : ObservableObject
{
    private string _original = "";

    public string Label => label;

    public string? Hint => hint;

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>What the user wrote, or null when they left the store's text alone.</summary>
    public string? Own => Clean(Text) is { Length: > 0 } text && text != _original ? text : null;

    /// <summary>Takes the store's text, unless the user already wrote something else.</summary>
    public void UseOriginal(string text)
    {
        var isUntouched = Own is null;
        _original = Clean(text);
        if (isUntouched)
        {
            Text = _original;
        }
    }

    /// <summary>A text box turns every new line into two characters.</summary>
    private static string Clean(string text) => text.ReplaceLineEndings("\n").Trim();
}
