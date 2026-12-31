using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.Shelves;

/// <summary>Searching and sorting with nothing but a controller.</summary>
internal sealed partial class LibraryViewModel
{
    private const string Space = "Space";
    private const string Delete = "Delete";
    private const string Done = "Done";

    /// <summary>Three rows of thirteen.</summary>
    public static IReadOnlyList<string> Keys { get; } =
        [.. "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(key => key.ToString()), Space, Delete, Done];

    /// <summary>The letters are on the screen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLeaveSearch))]
    public partial bool IsSearching { get; private set; }

    public bool CanLeaveSearch => IsSearching || HasWords;

    public bool HasWords => Search.Length > 0;

    public void Type(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            IsSearching = true;
            Search += text;
        }
    }

    /// <summary>First puts the letters away and leaves what was found, then shows everything again.</summary>
    /// <returns>False when there was no search to leave.</returns>
    public bool LeaveSearch()
    {
        var canLeave = CanLeaveSearch;
        if (IsSearching)
        {
            IsSearching = false;
        }
        else
        {
            Search = "";
        }

        return canLeave;
    }

    [RelayCommand]
    public void ToggleSearching()
    {
        ScrollPosition = 0;
        IsSearching = !IsSearching;
    }

    [RelayCommand]
    public void PressKey(string key)
    {
        switch (key)
        {
            case Done:
                IsSearching = false;
                break;
            case Delete:
                Search = Search.Length > 0 ? Search[..^1] : "";
                break;
            case Space:
                Search = Search.Length > 0 ? Search + " " : "";
                break;
            default:
                Search += Search.Length == 0 || Search[^1] == ' ' ? key : key.ToLowerInvariant();
                break;
        }
    }

    /// <summary>One button instead of a menu, because there are only a few ways to sort.</summary>
    [RelayCommand]
    private void SortNext()
    {
        var current = SortOptions.ToList().FindIndex(option => option.IsSelected);
        SortBy(SortOptions[(current + 1) % SortOptions.Count]);
    }
}
