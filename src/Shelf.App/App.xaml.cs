using System.Diagnostics;
using System.Windows;
using Shelf.App.Controls;
using Shelf.App.Shell;
using Shelf.App.Startup;
using Shelf.Infrastructure;
using Shelf.Infrastructure.Processes;

namespace Shelf.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private AppServices? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new SingleInstance("Shelf.App.Show");
        if (!_instance.IsFirst)
        {
            _instance.AskOtherToShow();
            Shutdown();
            return;
        }

        var folders = AppFolders.FromArguments(e.Args);
        _services = new AppServices(folders) { HoursHelper = new HoursHelper(AppContext.BaseDirectory, folders) };
        DispatcherUnhandledException += (_, problem) =>
            _services.Log.Write("Shelf stopped because of an unexpected problem", problem.Exception);
        TaskScheduler.UnobservedTaskException += (_, problem) =>
            _services.Log.Write("Something in the background failed", problem.Exception);
        _services.RestartNeeded += (_, _) => Restart(e.Args);
        Picture.Loader = _services.Pictures;
        PlayniteMove.RunOnce(_services);

        var window = new ShellWindow(new ShellViewModel(_services), _services);
        _instance.WhenAskedToShow(() => Dispatcher.BeginInvoke(window.BringToFront));
        window.Show();
    }

    private void Restart(string[] arguments)
    {
        // Let go of the "already open" sign first, or the new Shelf would only bring this one to the front.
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
