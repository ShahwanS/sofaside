using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Alcove.App.Controls;

/// <summary>A cover that can stand anywhere on a <see cref="CoverStage"/>.</summary>
/// <param name="Name">Shown while there is no picture.</param>
/// <param name="Cover">Where to look for the picture.</param>
/// <param name="LargestWidth">How large it gets at most. It is loaded sharp enough for that at once.</param>
internal sealed record CoverTile(string Name, IReadOnlyList<string?> Cover, double LargestWidth);

/// <summary>Where a cover stands.</summary>
/// <param name="X">Its left edge.</param>
/// <param name="Y">Its top edge.</param>
/// <param name="Width">Its height is always one and a half times that.</param>
/// <param name="Opacity">0 when it isn't wanted.</param>
/// <param name="Layer">Higher ones stand in front.</param>
/// <param name="Delay">How long it waits before it leaves, in milliseconds.</param>
internal readonly record struct CoverPlacement(
    double X, double Y, double Width, double Opacity = 1, int Layer = 0, int Delay = 0);

/// <summary>
/// Covers that walk from one arrangement to the next. They only move, grow and fade, which the graphics card does
/// without drawing them again.
/// </summary>
internal sealed class CoverStage : Canvas
{
    public static readonly DependencyProperty TilesProperty = DependencyProperty.Register(
        nameof(Tiles),
        typeof(IReadOnlyList<CoverTile>),
        typeof(CoverStage),
        new PropertyMetadata(null, (stage, _) => ((CoverStage)stage).Rebuild()));

    public static readonly DependencyProperty ArrangementProperty = DependencyProperty.Register(
        nameof(Arrangement),
        typeof(IReadOnlyList<CoverPlacement>),
        typeof(CoverStage),
        new PropertyMetadata(null, (stage, _) => ((CoverStage)stage).Arrange()));

    private const double TileWidth = 200;
    private const double HeightPerWidth = 1.5;
    private static readonly TimeSpan Walk = TimeSpan.FromMilliseconds(900);
    private static readonly IEasingFunction Ease = new QuinticEase { EasingMode = EasingMode.EaseInOut };
    private bool _isEmpty = true;

    public IReadOnlyList<CoverTile>? Tiles
    {
        get => (IReadOnlyList<CoverTile>?)GetValue(TilesProperty);
        set => SetValue(TilesProperty, value);
    }

    public IReadOnlyList<CoverPlacement>? Arrangement
    {
        get => (IReadOnlyList<CoverPlacement>?)GetValue(ArrangementProperty);
        set => SetValue(ArrangementProperty, value);
    }

    private void Rebuild()
    {
        Children.Clear();
        _isEmpty = true;
        foreach (var tile in Tiles ?? [])
        {
            Children.Add(CreateCover(tile));
        }

        Arrange();
    }

    private Grid CreateCover(CoverTile tile)
    {
        var picture = new Picture { Sources = tile.Cover, Corner = 8 };
        var name = new TextBlock
        {
            Text = tile.Name,
            Style = (Style)FindResource("Secondary"),
            FontSize = 20,
            Margin = new Thickness(14),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        var card = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(8) };
        picture.Settled += (_, _) => name.Visibility = picture.IsShowing ? Visibility.Hidden : Visibility.Visible;
        return new Grid
        {
            Width = TileWidth,
            Height = TileWidth * HeightPerWidth,
            Children = { card, name, picture },
            RenderTransform = new TransformGroup
            {
                Children = { new ScaleTransform(), new TranslateTransform() },
            },
        };
    }

    private void Arrange()
    {
        if (Arrangement is not { } arrangement || Children.Count != arrangement.Count)
        {
            return;
        }

        foreach (var (index, place) in arrangement.Index())
        {
            var cover = (Grid)Children[index];
            if (_isEmpty)
            {
                Deal(cover, place, Tiles![index].LargestWidth);
            }

            SetZIndex(cover, place.Layer);
            Send(cover, place);
        }

        _isEmpty = false;
    }

    /// <summary>The first time, all covers lie on one pile in the middle and are dealt from there.</summary>
    private void Deal(Grid cover, CoverPlacement place, double largestWidth)
    {
        var (scale, position) = TransformsOf(cover);
        scale.ScaleX = scale.ScaleY = place.Width / TileWidth;
        position.X = (Width - place.Width) / 2;
        position.Y = (Height - (place.Width * HeightPerWidth)) / 2;
        cover.Opacity = 0;
        cover.Children.OfType<Picture>().Single().GrowsTo = Math.Max(1, largestWidth / place.Width);
    }

    private static void Send(Grid cover, CoverPlacement place)
    {
        var (scale, position) = TransformsOf(cover);
        Move(scale, ScaleTransform.ScaleXProperty, place.Width / TileWidth, place.Delay);
        Move(scale, ScaleTransform.ScaleYProperty, place.Width / TileWidth, place.Delay);
        Move(position, TranslateTransform.XProperty, place.X, place.Delay);
        Move(position, TranslateTransform.YProperty, place.Y, place.Delay);
        Move(cover, OpacityProperty, place.Opacity, place.Delay);
    }

    private static (ScaleTransform Scale, TranslateTransform Position) TransformsOf(Grid cover)
    {
        var transforms = ((TransformGroup)cover.RenderTransform).Children;
        return ((ScaleTransform)transforms[0], (TranslateTransform)transforms[1]);
    }

    private static void Move(IAnimatable target, DependencyProperty property, double value, int delay)
    {
        var animation = Motion.IsOn
            ? new DoubleAnimation(value, Walk) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = Ease }
            : new DoubleAnimation(value, TimeSpan.Zero);
        target.BeginAnimation(property, animation);
    }
}
