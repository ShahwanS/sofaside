using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Alcove.App.Accounts;
using Alcove.App.Controls;
using Alcove.App.Editing;
using Alcove.App.GamePages;
using Alcove.App.Home;
using Alcove.App.Input;
using Alcove.App.Shell;
using Alcove.App.Startup;
using Alcove.Core.Games;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Alcove.Screens;

/// <summary>The walk through the app, in the order a person would take it.</summary>
internal sealed class Tour(
    ShellWindow window,
    ShellViewModel shell,
    AppServices services,
    string output,
    IReadOnlyList<string> games,
    bool showsFullScreen)
{
    private static readonly TimeSpan TimeToLoad = TimeSpan.FromSeconds(2.5);

    public async Task RunAsync()
    {
        await Capture("home");
        await CheckBanner();
        await CheckWheel();
        await CheckRow();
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
            await CheckTrailer((GameViewModel)shell.Page);
            ((GameViewModel)shell.Page).ToggleFavouriteCommand.Execute(null);
            await Capture("game-favourite-" + name);
            await Scroll(700, "game-lower-" + name);
        }

        if (games.Count > 1)
        {
            shell.GoBackCommand.Execute(null);
            await Capture("game-again");
        }

        await CaptureCollections();
        shell.ShowFreeGamesCommand.Execute(null);
        await Capture("free-games");
        shell.ShowSettingsCommand.Execute(null);
        await Capture("settings");
        await Scroll(700, "settings-lower");
        await CheckSignInPages();
        shell.Search = "man";
        await Capture("search");
        shell.Search = "zzzz";
        await Capture("search-nothing");

        using var self = Process.GetCurrentProcess();
        Console.WriteLine($"Memory after the tour: {self.PrivateMemorySize64 / 1024 / 1024} MB");
    }

    /// <summary>The stores' real pages have to open, with an address that Alcove would recognise at the end.</summary>
    private async Task CheckSignInPages()
    {
        foreach (var store in new[] { StoreId.Epic, StoreId.Gog })
        {
            var page = new SignInWindow(services.Accounts.Find(store)!, services.Folders.SignInBrowser)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                ShowActivated = false,
            };
            page.Show();
            await Task.Delay(TimeSpan.FromSeconds(7));
            var browser = FindAll<WebView2>(page).Single();
            Console.WriteLine($"Sign-in page of {store}: {browser.Source.Host}");
            using (var file = File.Create(Path.Combine(output, $"sign-in-{store}.png")))
            {
                await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
            }

            page.Close();
        }
    }

    /// <summary>Works on a copy: the tour puts a few games in made-up collections.</summary>
    private async Task CaptureCollections()
    {
        await AddGamesCheck.RunAsync(shell, Capture);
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
        ((EditGameViewModel)shell.Page).ShowDetailsCommand.Execute(null);
        await Capture("edit-details");
    }

    /// <summary>The banner has to move on by itself.</summary>
    private async Task CheckBanner()
    {
        var home = (HomeViewModel)shell.Page;
        var first = home.Current;
        await Task.Delay(TimeSpan.FromSeconds(8));
        if (home.Current == first)
        {
            throw new InvalidOperationException("The banner didn't turn to the next game.");
        }

        await Capture("home-next");
    }

    /// <summary>The video has to move, with sound, and the browser has to go away afterwards.</summary>
    private async Task CheckTrailer(GameViewModel page)
    {
        if (page.Media.FirstOrDefault(item => item.IsTrailer) is not { } trailer)
        {
            return;
        }

        trailer.OpenCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(1));
        var browser = FindAll<WebView2>(window).Single();
        browser.CoreWebView2.IsMuted = true;
        await Task.Delay(TimeSpan.FromSeconds(7));
        var state = await browser.ExecuteScriptAsync(
            "(v => [v.currentTime, v.videoWidth, v.webkitAudioDecodedByteCount, v.error && v.error.message])"
            + "(document.querySelector('video'))");
        Console.WriteLine($"Trailer: seconds, width, sound, problem = {state}");
        using (var file = File.Create(Path.Combine(output, "trailer.png")))
        {
            await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
        }

        await Capture("trailer-window");
        if (showsFullScreen)
        {
            await CheckFullScreen(browser);
        }

        // Not awaited: the key closes the browser, which then may never answer.
        _ = browser.CoreWebView2.CallDevToolsProtocolMethodAsync(
            "Input.dispatchKeyEvent", """{ "type": "keyDown", "key": "Escape", "windowsVirtualKeyCode": 27 }""");
        await Task.Delay(700);
        if (FindAll<WebView2>(window).Any())
        {
            throw new InvalidOperationException("Escape didn't close the trailer player.");
        }
    }

    /// <summary>Covers the real screen for a moment, so it only runs when asked for.</summary>
    private async Task CheckFullScreen(WebView2 browser)
    {
        // Browsers refuse full screen in a window that isn't in front.
        window.Activate();
        browser.Focus();
        await DoubleClick(browser);
        await Task.Delay(TimeSpan.FromSeconds(2));
        var full = Window.GetWindow(browser)!;
        var size = PresentationSource.FromVisual(full)!.CompositionTarget.TransformToDevice
            .Transform(new Point(browser.ActualWidth, browser.ActualHeight));
        var state = await browser.ExecuteScriptAsync(
            "(v => [innerWidth, innerHeight, screen.width, screen.height, v.currentTime, v.paused])"
            + "(document.querySelector('video'))");
        await DoubleClick(browser);
        await Task.Delay(TimeSpan.FromSeconds(1));
        var after = await browser.ExecuteScriptAsync("document.querySelector('video').currentTime");
        Console.WriteLine($"Full screen: {size}, page = {state}, later = {after}");
        if (full == window || Window.GetWindow(browser) != window || full.IsVisible)
        {
            throw new InvalidOperationException("The trailer didn't go to full screen and back.");
        }
    }

    /// <summary>Two quick clicks on the video. Browsers only allow full screen after real input.</summary>
    private static async Task DoubleClick(WebView2 browser)
    {
        for (var click = 1; click <= 2; click++)
        {
            foreach (var type in new[] { "mousePressed", "mouseReleased" })
            {
                await browser.CoreWebView2.CallDevToolsProtocolMethodAsync(
                    "Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new { type, x = 300, y = 200, button = "left", clickCount = click }));
            }
        }
    }

    /// <summary>A press on the arrow has to glide in small steps and end at the start of a cover.</summary>
    private async Task CheckRow()
    {
        const double card = 186;
        var strip = FindAll<Strip>(window).First(row => row.CanScroll);
        var row = FindAll<SmoothScrollViewer>(strip).First();
        var steps = new List<double> { row.HorizontalOffset };
        void Watch(object? sender, EventArgs e) => steps.Add(row.HorizontalOffset);
        CompositionTarget.Rendering += Watch;
        DirectionalInput.Press(FindAll<Button>(strip).Last(button => button.IsVisible && button.Tag is "\uE76C"));
        await Task.Delay(700);
        CompositionTarget.Rendering -= Watch;

        var frames = steps.Distinct().Count();
        var largest = steps.Zip(steps.Skip(1), (from, to) => to - from).Max();
        Console.WriteLine($"Row moved {steps[^1]:0} in {frames} frames, at most {largest:0} at once");
        if (frames < 10 || steps[^1] % card > 1)
        {
            throw new InvalidOperationException($"The row didn't glide to a cover: {steps[^1]}.");
        }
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
