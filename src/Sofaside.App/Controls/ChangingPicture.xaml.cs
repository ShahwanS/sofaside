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

    public static readonly DependencyProperty NextProperty = DependencyProperty.Register(
        nameof(Next),
        typeof(IReadOnlyList<IReadOnlyList<string>>),
        typeof(ChangingPicture),
        new PropertyMetadata(null, (element, _) => ((ChangingPicture)element).Prepare()));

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

    /// <summary>The pictures that may well come next. They are read before anyone asks for them.</summary>
    public IReadOnlyList<IReadOnlyList<string?>>? Next
    {
        get => (IReadOnlyList<IReadOnlyList<string?>>?)GetValue(NextProperty);
        set => SetValue(NextProperty, value);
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

    private void Prepare()
    {
        if (ActualWidth <= 0 || Picture.Loader is not { } loader)
        {
            return;
        }

        foreach (var sources in Next ?? [])
        {
            _ = loader.LoadAsync(sources, _shown.WidthInPixels());
        }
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
