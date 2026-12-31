using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sofaside.App.Pictures;

namespace Sofaside.App.Controls;

/// <summary>A page background that takes on a little of a cover's strongest colour.</summary>
internal sealed class TintedGrid : Grid
{
    public static readonly DependencyProperty SourcesProperty = DependencyProperty.Register(
        nameof(Sources),
        typeof(IReadOnlyList<string?>),
        typeof(TintedGrid),
        new PropertyMetadata(null, OnSourcesChanged));

    private const double AmountOfTint = 0.13;
    private const int SampleWidth = 320;

    public IReadOnlyList<string?>? Sources
    {
        get => (IReadOnlyList<string?>?)GetValue(SourcesProperty);
        set => SetValue(SourcesProperty, value);
    }

    private static void OnSourcesChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is IReadOnlyList<string?> sources && Picture.Loader is { } loader)
        {
            _ = ((TintedGrid)element).TintAsync(loader, sources);
        }
    }

    private async Task TintAsync(PictureLoader loader, IReadOnlyList<string?> sources)
    {
        if (await loader.LoadAsync(sources, SampleWidth) is { } picture)
        {
            var page = (Color)FindResource("PageColour");
            var tint = await Task.Run(() => PictureTools.FindTint(picture));
            Background = new SolidColorBrush(PictureTools.Mix(page, tint, AmountOfTint));
        }
    }
}
