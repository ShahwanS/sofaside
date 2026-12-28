using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Alcove.App.Pictures;

namespace Alcove.App.Controls;

/// <summary>
/// Shows the first picture it can find from a list of sources. Loads when it comes near the screen and lets go when
/// it is far away, so a long library costs no more memory than a short one.
/// </summary>
internal sealed class Picture : FrameworkElement
{
    public static readonly DependencyProperty SourcesProperty = DependencyProperty.Register(
        nameof(Sources), typeof(IReadOnlyList<string?>), typeof(Picture), new PropertyMetadata(null, OnSourcesChanged));

    public static readonly DependencyProperty CornerProperty = DependencyProperty.Register(
        nameof(Corner), typeof(double), typeof(Picture), new PropertyMetadata(0d));

    public static readonly DependencyProperty FitProperty = DependencyProperty.Register(
        nameof(Fit), typeof(PictureFit), typeof(Picture), new PropertyMetadata(PictureFit.Fill));

    public static readonly DependencyProperty IsShowingProperty = DependencyProperty.Register(
        nameof(IsShowing), typeof(bool), typeof(Picture), new PropertyMetadata(false));

    public static readonly DependencyProperty AlignmentYProperty = DependencyProperty.Register(
        nameof(AlignmentY), typeof(AlignmentY), typeof(Picture), new PropertyMetadata(AlignmentY.Center));

    public static readonly DependencyProperty GrowsToProperty = DependencyProperty.Register(
        nameof(GrowsTo), typeof(double), typeof(Picture), new PropertyMetadata(1d));

    public const int FadeMilliseconds = 350;
    private const double WideFrom = 1.3;
    private const double HazeOpacity = 0.45;
    private const int HazeWidth = 10;

    private SmoothScrollViewer? _page;
    private BitmapSource? _bitmap;

    /// <summary>A few pixels of a picture that is too wide. Stretched behind it, they look like a blur.</summary>
    private BitmapSource? _haze;
    private bool _isWanted;

    public Picture()
    {
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
        SizeChanged += (_, _) => CheckDistance();
    }

    /// <summary>Raised when the wanted picture starts to show, or when none of the sources had one.</summary>
    public event EventHandler? Settled;

    /// <summary>Set once when the app starts. XAML creates pictures, so it can't be passed to a constructor.</summary>
    public static PictureLoader? Loader { get; set; }

    public IReadOnlyList<string?>? Sources
    {
        get => (IReadOnlyList<string?>?)GetValue(SourcesProperty);
        set => SetValue(SourcesProperty, value);
    }

    public double Corner
    {
        get => (double)GetValue(CornerProperty);
        set => SetValue(CornerProperty, value);
    }

    public PictureFit Fit
    {
        get => (PictureFit)GetValue(FitProperty);
        set => SetValue(FitProperty, value);
    }

    public bool IsShowing
    {
        get => (bool)GetValue(IsShowingProperty);
        set => SetValue(IsShowingProperty, value);
    }

    public AlignmentY AlignmentY
    {
        get => (AlignmentY)GetValue(AlignmentYProperty);
        set => SetValue(AlignmentYProperty, value);
    }

    /// <summary>How many times its first size it may reach. It is loaded sharp enough for that at once.</summary>
    public double GrowsTo
    {
        get => (double)GetValue(GrowsToProperty);
        set => SetValue(GrowsToProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_bitmap is null)
        {
            return;
        }

        var area = new Rect(RenderSize);
        if (_haze is not null)
        {
            var haze = new ImageBrush(_haze) { Stretch = Stretch.UniformToFill, Opacity = HazeOpacity };
            drawingContext.DrawRoundedRectangle(haze, null, area, Corner, Corner);
            var height = area.Width * _bitmap.PixelHeight / _bitmap.PixelWidth;
            drawingContext.DrawImage(_bitmap, new Rect(0, (area.Height - height) / 2, area.Width, height));
            return;
        }

        var brush = new ImageBrush(_bitmap)
        {
            Stretch = Fit == PictureFit.Fill ? Stretch.UniformToFill : Stretch.Uniform,
            AlignmentX = Fit == PictureFit.Logo ? AlignmentX.Left : AlignmentX.Center,
            AlignmentY = Fit == PictureFit.Logo ? AlignmentY.Bottom : AlignmentY,
        };
        drawingContext.DrawRoundedRectangle(brush, null, area, Corner, Corner);
    }

    /// <summary>
    /// Some shops only have wide pictures. In the shape of a cover, filling it would cut off most of the title.
    /// </summary>
    private bool IsTooWide(BitmapSource bitmap) => Fit == PictureFit.Fill
        && ActualHeight > ActualWidth && bitmap.PixelWidth > bitmap.PixelHeight * WideFrom;

    private static void OnSourcesChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        var picture = (Picture)element;
        picture.Release();
        picture.CheckDistance();
    }

    private static SmoothScrollViewer? FindPage(DependencyObject element)
    {
        var parent = VisualTreeHelper.GetParent(element);
        while (parent is not null and not SmoothScrollViewer { IsSideways: false })
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        return (SmoothScrollViewer?)parent;
    }

    private void Attach()
    {
        _page = FindPage(this);
        if (_page is not null)
        {
            _page.ScrollChanged += OnPageScrolled;
        }

        CheckDistance();
    }

    private void Detach()
    {
        if (_page is not null)
        {
            _page.ScrollChanged -= OnPageScrolled;
            _page = null;
        }

        Release();
    }

    private void OnPageScrolled(object sender, ScrollChangedEventArgs e) => CheckDistance();

    private void CheckDistance()
    {
        if (!IsLoaded || ActualWidth <= 0)
        {
            return;
        }

        // Load within one screen of the visible part, release beyond two: the gap stops flicker at the edge.
        var distance = ScreensAway();
        if (distance > 2)
        {
            Release();
        }
        else if (distance <= 1 && !_isWanted)
        {
            _isWanted = true;
            _ = LoadAsync(Sources);
        }
    }

    private double ScreensAway()
    {
        if (_page is null || _page.ActualHeight <= 0 || !_page.IsAncestorOf(this))
        {
            return 0;
        }

        var top = TranslatePoint(default, _page).Y;
        var pixelsAway = Math.Max(0, Math.Max(top - _page.ActualHeight, -(top + ActualHeight)));
        return pixelsAway / _page.ActualHeight;
    }

    private async Task LoadAsync(IReadOnlyList<string?>? wanted)
    {
        if (Loader is null || wanted is null)
        {
            return;
        }

        var bitmap = await Loader.LoadAsync(wanted, WidthInPixels());
        if (!_isWanted || !ReferenceEquals(wanted, Sources))
        {
            return;
        }

        if (bitmap is not null)
        {
            _bitmap = Fit == PictureFit.Logo ? PictureTools.TrimEmptyBorder(bitmap) : bitmap;
            _haze = IsTooWide(_bitmap) ? PictureTools.Shrink(_bitmap, HazeWidth) : null;
            IsShowing = true;
            InvalidateVisual();
            this.FadeIn(FadeMilliseconds);
        }

        Settled?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Rounded up in steps, so resizing the window a little doesn't decode everything again.</summary>
    private int WidthInPixels()
    {
        const double step = 80;
        var width = PresentationSource.FromVisual(this)?.RootVisual is { } window && window.IsAncestorOf(this)
            ? TransformToAncestor(window).TransformBounds(new Rect(RenderSize)).Width
            : ActualWidth;
        return (int)(Math.Ceiling(width * GrowsTo * VisualTreeHelper.GetDpi(this).DpiScaleX / step) * step);
    }

    private void Release()
    {
        _isWanted = false;
        _bitmap = null;
        _haze = null;
        IsShowing = false;
        InvalidateVisual();
    }
}
