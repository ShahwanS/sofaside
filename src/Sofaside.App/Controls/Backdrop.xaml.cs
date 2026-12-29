using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

/// <summary>Wide artwork behind the top of a page.</summary>
public partial class Backdrop : UserControl
{
    public static readonly DependencyProperty SourcesProperty = DependencyProperty.Register(
        nameof(Sources), typeof(IReadOnlyList<string>), typeof(Backdrop));

    public Backdrop() => InitializeComponent();

    public IReadOnlyList<string?>? Sources
    {
        get => (IReadOnlyList<string?>?)GetValue(SourcesProperty);
        set => SetValue(SourcesProperty, value);
    }
}
