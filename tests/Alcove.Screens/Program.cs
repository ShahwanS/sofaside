using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using Alcove.App.Controls;
using Alcove.App.Shell;
using Alcove.App.Startup;
using Alcove.Infrastructure;

namespace Alcove.Screens;

/// <summary>
/// Opens the real window outside the visible screen, walks through the pages, and saves a picture of each.
/// Usage: Alcove.Screens --data (folder) --out (folder) [--width 1440] [--height 900] [--games "Name;Name"]
/// With an empty data folder it shows the first start instead.
/// With --couch it only looks at couch mode, with --menus at the small menus, and with --list at the library's list.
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

        // A plain application with Alcove's look. Alcove's own would start the real app, and its hours helper, as well.
        var theme = new Uri("/Alcove;component/Theme/Theme.xaml", UriKind.Relative);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = theme });

        var clock = Stopwatch.StartNew();
        var isForPage = args.Contains("--shop-window");
        using var services = isForPage
            ? new AppServices(folders) { InstalledPrograms = () => [] }
            : new AppServices(folders);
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
                    : args.Contains("--couch") ? tour.RunCouchAsync()
                    : tour.RunAsync());
            }
            catch (Exception problem)
            {
                Console.Error.WriteLine(problem);
                exitCode = 1;
            }

            app.Shutdown();
        };
        window.Show();
        app.Run();
        return exitCode;
    }

    private static string? Option(string[] args, string name) =>
        args.SkipWhile(arg => arg != name).ElementAtOrDefault(1);
}
