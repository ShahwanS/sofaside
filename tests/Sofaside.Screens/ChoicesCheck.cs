using System.Windows;
using Microsoft.Win32;
using Sofaside.App.Preferences;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.Screens;

/// <summary>Starts like Windows would start it, and then looks at the switches for that.</summary>
internal static class ChoicesCheck
{
    private const string Software = @"Software\Sofaside screens";

    /// <summary>In a place of their own, so that nothing really starts with Windows.</summary>
    public static SetupChoices Choices { get; } = new(Environment.ProcessPath!, Software);

    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, AppServices services, Func<string, Task> capture)
    {
        try
        {
            var wasDrawn = false;
            window.ContentRendered += (_, _) => wasDrawn = true;
            await Task.Delay(1500);
            Console.WriteLine($"Started: {window.WindowState}, drawn: {wasDrawn}");
            window.BringToFront();
            await Task.Delay(3000);
            var stores = services.Updater.Results.Count;
            Console.WriteLine($"Opened: {window.WindowState}, drawn: {wasDrawn}, stores read: {stores}");
            window.WindowState = WindowState.Normal;

            shell.ShowSettingsCommand.Execute(null);
            var settings = (SettingsViewModel)shell.Page;
            settings.StartsWithWindows = true;
            settings.ShowTabCommand.Execute(SettingsTab.General);
            await capture("choices-general");
            settings.ShowTabCommand.Execute(SettingsTab.Backup);
            await capture("choices-updates");
            settings.Update.IsAutomatic = true;
            await capture("choices-updates-on");
            Console.WriteLine($"Kept: {Choices.StartsWithWindows}, {Choices.UpdatesAutomatically}");
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(Software, throwOnMissingSubKey: false);
        }
    }
}
