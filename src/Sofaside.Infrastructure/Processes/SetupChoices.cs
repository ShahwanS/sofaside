using Microsoft.Win32;

namespace Sofaside.Infrastructure.Processes;

/// <summary>
/// What can be chosen in the installer as well as in Settings. The installer can't open the library, so these are kept
/// in Windows' registry, where both find them.
/// </summary>
/// <param name="program">The Sofaside that starts with Windows.</param>
/// <param name="software">Where programs keep their choices. Tests have their own place.</param>
public sealed class SetupChoices(string program, string software = "Software")
{
    /// <summary>Starts Sofaside without covering the screen.</summary>
    public const string MinimisedOption = "--minimised";

    private const string Name = "Sofaside";
    private const string UpdatesValue = "UpdateAutomatically";

    private readonly string _own = $@"{software}\Sofaside";
    private readonly string _startup = $@"{software}\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Where Windows notes what the user switched off in Task Manager. An odd first byte means off.</summary>
    private readonly string _allowed =
        $@"{software}\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public bool UpdatesAutomatically
    {
        get => Read(_own, UpdatesValue) is 1;
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(_own);
            key.SetValue(UpdatesValue, value ? 1 : 0);
        }
    }

    public bool StartsWithWindows
    {
        get => Read(_startup, Name) is string command
            && command.StartsWith($"\"{program}\"", StringComparison.OrdinalIgnoreCase)
            && !(Read(_allowed, Name) is byte[] and [var first, ..] && first % 2 == 1);
        set
        {
            using var startup = Registry.CurrentUser.CreateSubKey(_startup);
            using var allowed = Registry.CurrentUser.CreateSubKey(_allowed);
            allowed.DeleteValue(Name, throwOnMissingValue: false);
            if (value)
            {
                startup.SetValue(Name, $"\"{program}\" {MinimisedOption}");
            }
            else
            {
                startup.DeleteValue(Name, throwOnMissingValue: false);
            }
        }
    }

    private static object? Read(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue(name);
    }
}
