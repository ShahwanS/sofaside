using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Sofaside.App.Controls;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.App.Updates;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App;

public partial class App : Application
{
    private static readonly TimeSpan LongestInstall = TimeSpan.FromMinutes(2);

    private SingleInstance? _instance;
    private AppServices? _services;
    private bool _windowsIsClosing;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (AdministratorStep.From(e.Args) is { } step)
        {
            Shutdown(step.Run());
            return;
        }

        if (UpdateHandover.From(e.Args) is { } handover)
        {
            handover.Finish();
            Shutdown();
            return;
        }

        _instance = new SingleInstance(SingleInstance.AppName);
        if (!_instance.IsFirst)
        {
            _instance.TryHandOver(e.Args);
            Shutdown();
            return;
        }

        if (Sign.IsUp(UpdateHandover.InstallingSign))
        {
            // This one was started from the old files. Once the new ones are there, they get to open.
            Sign.WaitUntilGone(UpdateHandover.InstallingSign, LongestInstall);
            Restart(e.Args);
            return;
        }

        var folders = AppFolders.FromArguments(e.Args);
        var options = e.Args.Contains("--data") ? $"--data \"{folders.Data}\"" : "";
        DispatcherUnhandledException += (_, problem) => Explain(problem.Exception, folders);
        _services = new AppServices(folders)
        {
            HoursHelper = new HoursHelper(AppContext.BaseDirectory, folders),
            StartMenu = new StartMenuShortcut(StartMenuShortcut.DefaultFolder, Environment.ProcessPath!),
            Choices = new SetupChoices(Environment.ProcessPath!),
            UpdatesItself = true,
        };
        TaskScheduler.UnobservedTaskException += (_, problem) =>
            _services.Log.Write("Something in the background failed", problem.Exception);
        _services.RestartNeeded += (_, _) => Restart(e.Args);
        Picture.Loader = _services.Pictures;

        var shell = new ShellViewModel(_services)
        {
            Shortcuts = new TaskbarShortcuts(Environment.ProcessPath!, options),
        };
        var window = new ShellWindow(shell, _services);
        if (e.Args.Contains(SetupChoices.MinimisedOption))
        {
            window.ShowMinimised();
        }
        else
        {
            window.Show();
        }

        shell.Start(StartRequest.From(e.Args));
        _ = _instance.ListenAsync(arguments =>
        {
            window.BringToFront();
            shell.Start(StartRequest.From(arguments));
        });
    }

    /// <summary>Sofaside closes after this, and without a word that looks like nothing happened.</summary>
    private static void Explain(Exception problem, AppFolders folders)
    {
        var path = folders.LogFile("sofaside");
        new LogFile(path).Write("Sofaside stopped because of an unexpected problem", problem);
        MessageBox.Show(
            $"Sofaside ran into a problem and has to close. Your library is safe.\n\nDetails are in {path}",
            "Sofaside",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private void Restart(string[] arguments)
    {
        // Let go of the "already open" sign first, or the new Sofaside would only bring this one to the front.
        MainWindow?.Close();
        _instance?.Dispose();
        _instance = null;
        if (_services?.Updates.InstallAfterClosing(_services.Folders, opensAgain: true) != true)
        {
            Process.Start(
                Environment.ProcessPath!,
                arguments.Where(argument => argument != SetupChoices.MinimisedOption)).Dispose();
        }

        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);
        _windowsIsClosing = !e.Cancel;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Windows would stop the new version halfway through replacing the old one.
        if (!_windowsIsClosing)
        {
            _services?.Updates.InstallAfterClosing(_services.Folders, opensAgain: false);
        }

        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
