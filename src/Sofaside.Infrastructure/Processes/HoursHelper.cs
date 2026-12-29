using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace Sofaside.Infrastructure.Processes;

/// <summary>Starts and stops the hours helper, now and with Windows. Used by the app and the helper alike.</summary>
public sealed class HoursHelper(string programFolder, AppFolders folders)
{
    public const string InstanceName = "Sofaside.HoursHelper";
    public const string StopSignalName = "Sofaside.HoursHelper.Stop";
    private const string ProgramName = "Sofaside.Tracker.exe";
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupName = "Sofaside hours helper";

    private string ProgramPath => Path.Combine(programFolder, ProgramName);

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
        startup.SetValue(StartupName, $"\"{ProgramPath}\" {Arguments}");
        Start();
    }

    /// <summary>Starts it now, without changing whether it starts with Windows.</summary>
    public void Start()
    {
        if (!IsRunning && File.Exists(ProgramPath))
        {
            Process.Start(new ProcessStartInfo(ProgramPath, Arguments) { UseShellExecute = false })?.Dispose();
        }
    }

    public static void TurnOff()
    {
        using var startup = Registry.CurrentUser.CreateSubKey(StartupKey);
        startup.DeleteValue(StartupName, throwOnMissingValue: false);
        AskToStop();
    }

    /// <summary>
    /// Stops it for now and waits until it is gone, because Windows locks the files of a running program. The helper
    /// of a Sofaside in another folder is left alone.
    /// </summary>
    /// <returns>False when it wasn't running.</returns>
    /// <exception cref="TimeoutException">It is still running.</exception>
    public bool Stop(TimeSpan patience)
    {
        var name = Path.GetFileNameWithoutExtension(ProgramName);
        var running = Process.GetProcessesByName(name).Where(process => IsThisOne(process)).ToList();
        if (running.Count == 0)
        {
            return false;
        }

        AskToStop();
        return running.All(process => process.WaitForExit(patience))
            ? true
            : throw new TimeoutException("The hours helper didn't stop.");
    }

    private bool IsThisOne(Process process)
    {
        try
        {
            return string.Equals(
                process.MainModule?.FileName, Path.GetFullPath(ProgramPath), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception problem) when (problem is Win32Exception or InvalidOperationException)
        {
            // Another user's, or one that has just stopped.
            return false;
        }
    }

    private static void AskToStop()
    {
        if (EventWaitHandle.TryOpenExisting(StopSignalName, out var signal))
        {
            signal.Set();
            signal.Dispose();
        }
    }
}
