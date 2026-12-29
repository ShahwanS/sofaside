using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Sofaside.App.Controls;

/// <summary>Opens its menu below itself. Windows only opens one by right click.</summary>
internal sealed class MenuButton : Button
{
    protected override void OnClick()
    {
        base.OnClick();
        if (ContextMenu is { } menu)
        {
            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }
}
