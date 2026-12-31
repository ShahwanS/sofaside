using CommunityToolkit.Mvvm.ComponentModel;

namespace Sofaside.App.Input;

/// <summary>What is printed on the buttons that Sofaside uses.</summary>
internal sealed record ButtonNames(
    string Select, string Back, string Surprise, string Search, string Pages, string Menu);

/// <summary>The controller that was used last, for the screens that show its buttons.</summary>
internal sealed partial class ControllerInfo : ObservableObject
{
    /// <summary>Null when none is connected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    public partial string? Name { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    public partial ButtonNames Buttons { get; private set; } = NamesFor(GamepadKind.Xbox);

    public string Description => Name is null
        ? "None is connected. Plug one in or pair it with Windows at any time."
        : $"{Name}. {Buttons.Select} opens, {Buttons.Back} goes back, {Buttons.Menu} fills the screen.";

    /// <returns>True when this is a controller that wasn't here before.</returns>
    public bool Update(GamepadState state)
    {
        var isNew = state.Name is not null && state.Name != Name;
        Name = state.Name;
        if (state.Name is not null)
        {
            Buttons = NamesFor(state.Kind);
        }

        return isNew;
    }

    private static ButtonNames NamesFor(GamepadKind kind) => kind switch
    {
        GamepadKind.PlayStation => new ButtonNames("✕", "○", "△", "□", "L1  R1", "☰"),
        GamepadKind.Nintendo => new ButtonNames("A", "B", "Y", "X", "L  R", "+"),
        _ => new ButtonNames("A", "B", "Y", "X", "LB  RB", "☰"),
    };
}
