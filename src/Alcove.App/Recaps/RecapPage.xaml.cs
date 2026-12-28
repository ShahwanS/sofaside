using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Alcove.App.Controls;
using Alcove.App.Input;

namespace Alcove.App.Recaps;

/// <summary>
/// Brings the words in once the covers have arrived, and turns to the next scene for someone who only wants to
/// watch. It waits while the window isn't in front, and always when Windows' animations are off.
/// </summary>
public partial class RecapPage : UserControl, IHandlesArrows
{
    private const double WordsWait = 0.75;
    private static readonly TimeSpan SceneLength = TimeSpan.FromSeconds(6.5);

    /// <summary>The top games arrive one by one, so that scene takes longer.</summary>
    private static readonly TimeSpan LongSceneLength = TimeSpan.FromSeconds(9);

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private RecapViewModel? _recap;

    public RecapPage()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => TurnByItself();
        Loaded += (_, _) => Begin();
        Unloaded += (_, _) => End();
    }

    /// <summary>Left and right turn the scenes. On the last one they also move between its buttons.</summary>
    bool IHandlesArrows.TryMove(FocusNavigationDirection direction)
    {
        var command = direction switch
        {
            FocusNavigationDirection.Right => _recap?.NextCommand,
            FocusNavigationDirection.Left when _recap?.IsLast == false || SaveButton.IsKeyboardFocused =>
                _recap?.PreviousCommand,
            _ => null,
        };
        if (command?.CanExecute(null) != true)
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    private void Begin()
    {
        _recap = (RecapViewModel)DataContext;
        _recap.PropertyChanged += OnRecapChanged;
        ShowWords();
    }

    private void End()
    {
        _timer.Stop();
        if (_recap is not null)
        {
            _recap.PropertyChanged -= OnRecapChanged;
        }
    }

    private void OnRecapChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RecapViewModel.Arrangement))
        {
            ShowWords();
        }
    }

    private void TurnByItself()
    {
        if (Motion.IsOn && Window.GetWindow(this)?.IsActive == true)
        {
            _recap?.NextCommand.Execute(null);
        }
    }

    private void ShowWords()
    {
        var scene = _recap!.Scene;
        var words = new Dictionary<RecapScene, FrameworkElement>
        {
            [RecapScene.Opening] = OpeningWords,
            [RecapScene.Total] = TotalWords,
            [RecapScene.TopGames] = TopGamesWords,
            [RecapScene.Favourite] = FavouriteWords,
            [RecapScene.Genres] = GenresWords,
            [RecapScene.Rhythm] = RhythmWords,
            [RecapScene.Poster] = PosterWords,
        };
        foreach (var (of, element) in words)
        {
            Fade(element, of == scene ? 1 : 0, of == scene ? WordsWait : 0);
        }

        Fade(Behind, scene == RecapScene.Favourite ? 1 : 0, 0);
        if (scene == RecapScene.Total)
        {
            Total.CountUp();
        }

        _timer.Stop();
        _timer.Interval = scene == RecapScene.TopGames ? LongSceneLength : SceneLength;
        _timer.IsEnabled = !_recap.IsLast;
        Dispatcher.BeginInvoke(() => (_recap.IsLast ? SaveButton : NextButton).Focus(), DispatcherPriority.Input);
    }

    private static void Fade(FrameworkElement element, double opacity, double wait)
    {
        var length = Motion.IsOn ? TimeSpan.FromMilliseconds(450) : TimeSpan.Zero;
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, length)
        {
            BeginTime = TimeSpan.FromSeconds(Motion.IsOn ? wait : 0),
        });
    }

    /// <summary>Straight into the Pictures folder: a controller can't use Windows' own dialog.</summary>
    private void OnSavePicture(object sender, RoutedEventArgs e)
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        try
        {
            using var file = File.Create(Path.Combine(folder, _recap!.PictureName));
            Save(file);
            _recap.Say($"Saved as \"{_recap.PictureName}\" in your Pictures folder.");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            _recap!.Say("Couldn't save the picture in your Pictures folder.");
        }
    }

    /// <summary>In full HD, whatever the size of the window.</summary>
    internal void Save(Stream file)
    {
        const int width = 1920;
        const int height = 1080;

        // On the page there are buttons below the poster. Without them it moves to the middle.
        const double lower = 85;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var area = new Rect(0, 0, width, height);
            context.DrawRectangle((Brush)FindResource("Page"), null, area);
            var stage = new Rect(0, -lower, Stage.ActualWidth, Stage.ActualHeight);
            context.DrawRectangle(
                new VisualBrush(Stage) { Viewbox = stage, ViewboxUnits = BrushMappingMode.Absolute }, null, area);
        }

        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(file);
    }
}
