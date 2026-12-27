using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Alcove.App.Controls;
using Alcove.App.Input;
using Alcove.App.Shell;
using Alcove.App.Startup;

namespace Alcove.Screens;

/// <summary>The walk through the app, in the order a person would take it.</summary>
internal sealed class Tour(
    ShellWindow window,
    ShellViewModel shell,
    AppServices services,
    string output,
    IReadOnlyList<string> games)
{
    private static readonly TimeSpan TimeToLoad = TimeSpan.FromSeconds(2.5);

    public async Task RunAsync()
    {
        await Capture("home");
        await CheckWheel();
        await Scroll(700, "home-rows");
        PressLibrary();
        await Capture("library");
        await Scroll(1500, "library-lower");
        foreach (var name in games)
        {
            var entry = services.Library.Entries
                .First(e => e.Game.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            shell.OpenGame(entry.Game.Id);
            await Capture("game-" + name);
            await Scroll(700, "game-lower-" + name);
        }

        if (games.Count > 1)
        {
            shell.GoBackCommand.Execute(null);
            await Capture("game-again");
        }

        await CaptureCollections();
        shell.ShowSettingsCommand.Execute(null);
        await Capture("settings");
        await Scroll(700, "settings-lower");
        shell.Search = "man";
        await Capture("search");
        shell.Search = "zzzz";
        await Capture("search-nothing");

        using var self = Process.GetCurrentProcess();
        Console.WriteLine($"Memory after the tour: {self.PrivateMemorySize64 / 1024 / 1024} MB");
    }

    /// <summary>Works on a copy: the tour puts a few games in made-up collections.</summary>
    private async Task CaptureCollections()
    {
        var chosen = services.Library.Entries.OrderByDescending(entry => entry.Played).Take(9).ToList();
        foreach (var (index, entry) in chosen.Index())
        {
            var name = index % 2 == 0 ? "With friends" : "Finish this winter";
            services.Library.Update(entry.Game.Id, game => game with { Collections = [name] });
        }

        shell.ShowCollection("With friends");
        await Capture("collection");
        shell.EditGame(chosen[3].Game.Id);
        await Capture("edit");
    }

    /// <summary>The way a controller does it, which isn't the same as a click.</summary>
    private void PressLibrary()
    {
        DirectionalInput.Press(FindAll<ChoiceButton>(window).First(button => button.Content is "Library"));
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (!shell.IsLibrary)
        {
            throw new InvalidOperationException("Pressing Library with a controller didn't open it.");
        }
    }

    /// <summary>Two quick turns of the wheel have to add up, and the page has to stay where they lead.</summary>
    private async Task CheckWheel()
    {
        const int notch = 120;
        const double expected = 2 * notch * 1.3;
        var scroller = FindAll<SmoothScrollViewer>(window).First(viewer => !viewer.IsSideways);
        for (var turn = 0; turn < 2; turn++)
        {
            scroller.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -notch)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
            });
            await Task.Delay(60);
        }

        await Task.Delay(500);
        if (Math.Abs(scroller.VerticalOffset - expected) > 1)
        {
            throw new InvalidOperationException($"The wheel led to {scroller.VerticalOffset}, not {expected}.");
        }
    }

    private async Task Scroll(double position, string name)
    {
        shell.Page.ScrollPosition = position;
        FindAll<SmoothScrollViewer>(window).First(viewer => !viewer.IsSideways).ScrollToVerticalOffset(position);
        await Capture(name);
    }

    private async Task Capture(string name)
    {
        await Task.Delay(TimeToLoad);
        var root = (FrameworkElement)window.Content;
        var picture = new RenderTargetBitmap(
            (int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var area = new Rect(root.RenderSize);
            context.DrawRectangle(window.Background, null, area);
            var wholeWindow = new VisualBrush(root) { Viewbox = area, ViewboxUnits = BrushMappingMode.Absolute };
            context.DrawRectangle(wholeWindow, null, area);
        }

        picture.Render(visual);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(output, name.Replace(' ', '-') + ".png"));
        encoder.Save(file);
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject parent)
        where T : DependencyObject =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(index => VisualTreeHelper.GetChild(parent, index))
            .SelectMany(child => child is T found ? FindAll<T>(child).Prepend(found) : FindAll<T>(child));
}
