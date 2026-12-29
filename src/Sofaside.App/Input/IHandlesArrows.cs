using System.Windows.Input;

namespace Sofaside.App.Input;

/// <summary>Part of a page that decides itself where some arrows lead, instead of to the nearest control.</summary>
internal interface IHandlesArrows
{
    /// <returns>False to leave this arrow to the window.</returns>
    bool TryMove(FocusNavigationDirection direction);
}
