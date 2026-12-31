using CommunityToolkit.Mvvm.ComponentModel;

namespace Sofaside.App.Editing;

/// <summary>One detail as text. Empty means: use what the store says.</summary>
/// <param name="label">What it is.</param>
/// <param name="format">How to write it.</param>
/// <param name="storeDecides">Whether what the store says can't be changed.</param>
internal sealed partial class DetailFieldViewModel(string label, string format, bool storeDecides) : ObservableObject
{
    private string _original = "";

    public string Label => label;

    public string? Hint => IsFixed ? null : format;

    /// <summary>The store said it, so it can only be read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    public partial bool IsFixed { get; private set; }

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>What the user wrote, or null when they left the store's text alone.</summary>
    public string? Own => !IsFixed && Clean(Text) is { Length: > 0 } text && text != _original ? text : null;

    /// <summary>Takes the store's text, unless the user already wrote something else and may do so.</summary>
    public void UseOriginal(string text)
    {
        var isUntouched = Own is null;
        _original = Clean(text);
        IsFixed = storeDecides && _original.Length > 0;
        if (isUntouched || IsFixed)
        {
            Text = _original;
        }
    }

    /// <summary>A text box turns every new line into two characters.</summary>
    private static string Clean(string text) => text.ReplaceLineEndings("\n").Trim();
}
