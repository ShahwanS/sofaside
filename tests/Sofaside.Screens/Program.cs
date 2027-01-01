using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using Sofaside.App.Controls;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.Infrastructure;

namespace Sofaside.Screens;

/// <summary>
/// Opens the real window outside the visible screen, walks through the pages, and saves a picture of each.
/// Usage: Sofaside.Screens --data (folder) --out (folder) [--width 1440] [--height 900] [--games "Name;Name"]
/// With an empty data folder it shows the first start instead.
/// With --trailer it only plays a trailer of each game it was given.
/// With --choices it starts minimised, like with Windows, and looks at the switches for that.
/// With --facts it looks at what is said about each game it was given, and scans for games again.
/// With --playing it plays a small program and ends it.
/// With --speed it measures how smoothly couch mode moves.
/// With --work it measures starting, reading the stores and lying still.
/// With --couch it only looks at couch mode, with --menus at the small menus, and with --list at the library's list.
/// With --controller it uses the settings in couch mode with a made-up controller.
/// With --shop-window it takes sharp pictures of a made-up library for the download page. Needs an empty folder.
/// With --full-screen it also tries a trailer on the whole screen, which is visible for two seconds.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var folders = AppFolders.FromArguments(args);
        var output = Directory.CreateDirectory(Option(args, "--out") ?? "screens").FullName;

        // A plain application with Sofaside's look. Its own would start the real app, and the hours helper, as well.
        var theme = new Uri("/Sofaside;component/Theme/Theme.xaml", UriKind.Relative);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = theme });

        var clock = Stopwatch.StartNew();
        var isForPage = args.Contains("--shop-window");
        using var services = isForPage
            ? new AppServices(folders) { InstalledPrograms = () => [] }
            : new AppServices(folders) { Choices = ChoicesCheck.Choices };
        Picture.Loader = services.Pictures;
        if (isForPage)
        {
            services.ChangeSettings(settings => settings with
            {
                NeedsWelcome = false,
                SeenVersion = "99.0",
                LookUpGamesOnline = true,
            });
        }

        var shell = new ShellViewModel(services);
        var window = new ShellWindow(shell, services)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowState = WindowState.Normal,
            Left = -20000,
            Top = 0,
            Width = int.Parse(Option(args, "--width") ?? "1440", CultureInfo.InvariantCulture),
            Height = int.Parse(Option(args, "--height") ?? "900", CultureInfo.InvariantCulture),
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        window.ContentRendered += (_, _) => Console.WriteLine($"First picture after {clock.ElapsedMilliseconds} ms");

        var games = (Option(args, "--games") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        var tour = new Tour(window, shell, services, output, games, args.Contains("--full-screen"))
        {
            Sharpness = isForPage ? 2 : 1,
            NotesPlaces = isForPage,
        };
        var exitCode = 0;
        window.Loaded += async (_, _) =>
        {
            try
            {
                await (isForPage ? tour.RunShopWindowAsync()
                    : services.Settings.NeedsWelcome ? tour.RunFirstStartAsync()
                    : args.Contains("--menus") ? tour.RunMenusAsync()
                    : args.Contains("--list") ? tour.RunListAsync()
                    : args.Contains("--trailer") ? tour.RunTrailersAsync()
                    : args.Contains("--choices") ? tour.RunChoicesAsync()
                    : args.Contains("--facts") ? tour.RunFactsAsync()
                    : args.Contains("--playing") ? tour.RunPlayingAsync()
                    : args.Contains("--speed") ? SpeedCheck.RunAsync(window, shell, window.Input, services)
                    : args.Contains("--work") ? WorkCheck.RunAsync(window, shell, services)
                    : args.Contains("--couch") ? tour.RunCouchAsync()
                    : args.Contains("--controller") ? ControllerCheck.RunAsync(window, shell)
                    : tour.RunAsync());
            }
            catch (Exception problem)
            {
                Console.Error.WriteLine(problem);
                exitCode = 1;
            }

            app.Shutdown();
        };
        if (args.Contains("--choices"))
        {
            window.ShowMinimised();
        }
        else
        {
            window.Show();
        }

        app.Run();
        return exitCode;
    }

    private static string? Option(string[] args, string name) =>
        args.SkipWhile(arg => arg != name).ElementAtOrDefault(1);
}
