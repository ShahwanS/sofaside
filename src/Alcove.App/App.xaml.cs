using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Alcove.App.Controls;
using Alcove.App.Shell;
using Alcove.App.Startup;
using Alcove.Infrastructure;
using Alcove.Infrastructure.Processes;

namespace Alcove.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private AppServices? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new SingleInstance("Alcove.App");
        if (!_instance.IsFirst)
        {
            _instance.TryHandOver(e.Args);
            Shutdown();
            return;
        }

        var folders = AppFolders.FromArguments(e.Args);
        var options = e.Args.Contains("--data") ? $"--data \"{folders.Data}\"" : "";
        DispatcherUnhandledException += (_, problem) => Explain(problem.Exception, folders);
        _services = new AppServices(folders)
        {
            HoursHelper = new HoursHelper(AppContext.BaseDirectory, folders),
            StartMenu = new StartMenuShortcut(StartMenuShortcut.DefaultFolder, Environment.ProcessPath!),
        };
        TaskScheduler.UnobservedTaskException += (_, problem) =>
            _services.Log.Write("Something in the background failed", problem.Exception);
        _services.RestartNeeded += (_, _) => Restart(e.Args);
        Picture.Loader = _services.Pictures;
        PlayniteMove.RunOnce(_services);

        var shell = new ShellViewModel(_services)
        {
            Shortcuts = new TaskbarShortcuts(Environment.ProcessPath!, options, _services.Log),
        };
        var window = new ShellWindow(shell, _services);
        window.Show();
        shell.Start(StartRequest.From(e.Args));
        _ = _instance.ListenAsync(arguments =>
        {
            window.BringToFront();
            shell.Start(StartRequest.From(arguments));
        });
        Dispatcher.BeginInvoke(() => Task.Run(_services.StartSteamEarly), DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Alcove closes after this, and without a word that looks like nothing happened.</summary>
    private static void Explain(Exception problem, AppFolders folders)
    {
        var path = folders.LogFile("alcove");
        new LogFile(path).Write("Alcove stopped because of an unexpected problem", problem);
        MessageBox.Show(
            $"Alcove ran into a problem and has to close. Your library is safe.\n\nDetails are in {path}",
            "Alcove",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private void Restart(string[] arguments)
    {
        // Let go of the "already open" sign first, or the new Alcove would only bring this one to the front.
        MainWindow?.Close();
        _instance?.Dispose();
        _instance = null;
        Process.Start(Environment.ProcessPath!, arguments).Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
