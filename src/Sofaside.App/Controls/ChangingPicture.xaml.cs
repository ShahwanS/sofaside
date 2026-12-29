using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

/// <summary>A picture that can change: the new one fades in over the one before it.</summary>
public partial class ChangingPicture : UserControl
{
    public static readonly DependencyProperty SourcesProperty = DependencyProperty.Register(
        nameof(Sources),
        typeof(IReadOnlyList<string>),
        typeof(ChangingPicture),
        new PropertyMetadata(null, OnSourcesChanged));

    private Picture _shown;
    private Picture? _incoming;

    public ChangingPicture()
    {
        InitializeComponent();
        _shown = First;
    }

    public IReadOnlyList<string?>? Sources
    {
        get => (IReadOnlyList<string?>?)GetValue(SourcesProperty);
        set => SetValue(SourcesProperty, value);
    }

    private static void OnSourcesChanged(DependencyObject element, DependencyPropertyChangedEventArgs e) =>
        ((ChangingPicture)element).Replace((IReadOnlyList<string?>?)e.NewValue);

    private void Replace(IReadOnlyList<string?>? sources)
    {
        if (sources is null)
        {
            First.Sources = null;
            Second.Sources = null;
            _incoming = null;
            return;
        }

        _incoming = _shown == First ? Second : First;
        Panel.SetZIndex(_incoming, 1);
        Panel.SetZIndex(_shown, 0);
        _incoming.Sources = sources;
    }

    private async void OnSettled(object? sender, EventArgs e)
    {
        if (sender != _incoming)
        {
            return;
        }

        var old = _shown;
        _shown = _incoming!;
        _incoming = null;
        await Task.Delay(Picture.FadeMilliseconds);
        if (old != _incoming && old != _shown)
        {
            old.Sources = null;
        }
    }
}
