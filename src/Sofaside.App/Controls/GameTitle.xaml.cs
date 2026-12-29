using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

public partial class GameTitle : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(GameTitle));

    public static readonly DependencyProperty LogoProperty = DependencyProperty.Register(
        nameof(Logo), typeof(IReadOnlyList<string>), typeof(GameTitle));

    public GameTitle() => InitializeComponent();

    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IReadOnlyList<string?>? Logo
    {
        get => (IReadOnlyList<string?>?)GetValue(LogoProperty);
        set => SetValue(LogoProperty, value);
    }
}
