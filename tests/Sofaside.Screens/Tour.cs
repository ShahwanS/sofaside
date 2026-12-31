using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Sofaside.App.Accounts;
using Sofaside.App.Controls;
using Sofaside.App.Editing;
using Sofaside.App.GamePages;
using Sofaside.App.Home;
using Sofaside.App.Input;
using Sofaside.App.Preferences;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.App.Welcome;
using Sofaside.Core.Games;

namespace Sofaside.Screens;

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

    /// <summary>How many pixels each side of a point gets.</summary>
    public int Sharpness { get; init; } = 1;

    /// <summary>Whether to write down where the buttons are.</summary>
    public bool NotesPlaces { get; init; }

    public Task RunShopWindowAsync() => ShopWindow.RunAsync(window, shell, services, Capture);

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
            OpenGame(name);
            await Capture("game-" + name);
            await TrailerCheck.RunAsync(window, (GameViewModel)shell.Page, output, showsFullScreen, Capture);
            ((GameViewModel)shell.Page).ToggleFavouriteCommand.Execute(null);
            await Capture("game-favourite-" + name);
            ((GameViewModel)shell.Page).ToggleReadingCommand.Execute(null);
            await Capture("game-reading-" + name);
            ((GameViewModel)shell.Page).ToggleReadingCommand.Execute(null);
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
        shell.ShowWhatsNew();
        await Capture("whats-new");
        shell.ShowSettingsCommand.Execute(null);
        await Capture("settings");
        foreach (var tab in Enum.GetValues<SettingsTab>().Skip(1))
        {
            ((SettingsViewModel)shell.Page).ShowTabCommand.Execute(tab);
            await Capture($"settings-{tab}");
        }

        await RunMenusAsync();
        await RunListAsync();
        await RunCouchAsync();
        await CheckSignInPages();
        shell.Search = "man";
        await Capture("search");
        FindAll<Button>(window).Single(button => button.Name == "ClearSearch")
            .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Console.WriteLine($"The X {(shell.Search.Length == 0 ? "clears" : "DOESN'T CLEAR")} the search");
        await Capture("search-cleared");
        shell.Search = "zzzz";
        await Capture("search-nothing");

        using var self = Process.GetCurrentProcess();
        Console.WriteLine($"Memory after the tour: {self.PrivateMemorySize64 / 1024 / 1024} MB");
    }

    public async Task RunTrailersAsync()
    {
        foreach (var name in games)
        {
            OpenGame(name);
            await Capture("trailer-page-" + name);
            await TrailerCheck.RunAsync(window, (GameViewModel)shell.Page, output, showsFullScreen, Capture);
        }
    }

    private void OpenGame(string name) => shell.OpenGame(services.Library.Entries
        .First(entry => entry.Game.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).Game.Id);

    public Task RunMenusAsync() => MenuCheck.RunAsync(window, shell, output, Capture);

    public Task RunFactsAsync() => FactsCheck.RunAsync(shell, services, games, Scroll, Capture);

    public Task RunChoicesAsync() => ChoicesCheck.RunAsync(window, shell, services, Capture);

    public Task RunPlayingAsync() => PlayingCheck.RunAsync(window, shell, services, output, Capture);

    public Task RunListAsync() => ListCheck.RunAsync(window, shell, Capture);

    public Task RunCouchAsync()
    {
        var played = services.Library.Entries.MaxBy(entry => entry.Played)!;
        return CouchCheck.RunAsync(window, shell, services.Controller, played.Game.Id, showsFullScreen, Capture);
    }

    /// <summary>What someone sees who has just downloaded Sofaside.</summary>
    public async Task RunFirstStartAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
        await Capture("welcome-intro");
        ((WelcomeViewModel)shell.Page).GetStartedCommand.Execute(null);
        await Capture("welcome");
        ((WelcomeViewModel)shell.Page).ShowOtherGamesCommand.Execute(null);
        await Capture("welcome-add-games");
        shell.GoBackCommand.Execute(null);
        ((WelcomeViewModel)shell.Page).FinishCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(15));
        await Capture("welcome-home");
        shell.ShowSettingsCommand.Execute(null);
        await Scroll(500, "welcome-settings");
    }

    /// <summary>The stores' real pages have to open, with an address that Sofaside recognises at the end.</summary>
    private async Task CheckSignInPages()
    {
        foreach (var store in new[] { StoreId.Epic, StoreId.Gog, StoreId.Steam })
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
        var size = root.LayoutTransform.TransformBounds(new Rect(root.RenderSize)).Size;
        var picture = new RenderTargetBitmap(
            (int)size.Width * Sharpness, (int)size.Height * Sharpness, 96 * Sharpness, 96 * Sharpness,
            PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var area = new Rect(size);
            context.DrawRectangle(window.Background, null, area);
            var wholeWindow = new VisualBrush(root) { Viewbox = area, ViewboxUnits = BrushMappingMode.Absolute };
            context.DrawRectangle(wholeWindow, null, area);
        }

        picture.Render(visual);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(output, name.Replace(' ', '-').Replace(':', '-') + ".png"));
        encoder.Save(file);
        if (NotesPlaces)
        {
            Places.Note(Path.Combine(output, "places.txt"), name, root);
        }
    }

    internal static IEnumerable<T> FindAll<T>(DependencyObject parent)
        where T : DependencyObject =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(index => VisualTreeHelper.GetChild(parent, index))
            .SelectMany(child => child is T found ? FindAll<T>(child).Prepend(found) : FindAll<T>(child));
}
