using System.Diagnostics;
using Microsoft.Win32;

namespace Alcove.Infrastructure.Processes;

/// <summary>Starts and stops the hours helper, now and with Windows. Used by the app and the helper alike.</summary>
public sealed class HoursHelper(string programFolder, AppFolders folders)
{
    public const string InstanceName = "Alcove.HoursHelper";
    public const string StopSignalName = "Alcove.HoursHelper.Stop";
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupName = "Alcove hours helper";

    /// <summary>What the helper was called when the app was named Shelf.</summary>
    private const string FormerStartupName = "Shelf hours helper";
    private const string FormerStopSignalName = "Shelf.HoursHelper.Stop";

    private string ProgramPath => Path.Combine(programFolder, "Alcove.Tracker.exe");

    private string Arguments => $"--data \"{folders.Data}\"";

    public static bool IsRunning
    {
        get
        {
            var exists = Mutex.TryOpenExisting(InstanceName, out var mutex);
            mutex?.Dispose();
            return exists;
        }
    }

    public void TurnOn()
    {
        using var startup = Registry.CurrentUser.CreateSubKey(StartupKey);
        startup.DeleteValue(FormerStartupName, throwOnMissingValue: false);
        Stop(FormerStopSignalName);
        startup.SetValue(StartupName, $"\"{ProgramPath}\" {Arguments}");
        if (!IsRunning && File.Exists(ProgramPath))
        {
            Process.Start(new ProcessStartInfo(ProgramPath, Arguments) { UseShellExecute = false })?.Dispose();
        }
    }

    public static void TurnOff()
    {
        using var startup = Registry.CurrentUser.CreateSubKey(StartupKey);
        startup.DeleteValue(StartupName, throwOnMissingValue: false);
        Stop(StopSignalName);
    }

    private static void Stop(string signalName)
    {
        if (EventWaitHandle.TryOpenExisting(signalName, out var signal))
        {
            signal.Set();
            signal.Dispose();
        }
    }
}
