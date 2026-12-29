using System.Security;
using Microsoft.Win32;

namespace Sofaside.Stores.Reading;

/// <summary>One registry key as plain text values. Tests build these by hand.</summary>
public sealed record RegistryRecord(string Name, IReadOnlyDictionary<string, string> Values)
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public string? this[string value] =>
        Values.TryGetValue(value, out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    /// <summary>
    /// Windows' own uninstall list. It has three parts: 32-bit programs, 64-bit programs and those of this user only.
    /// </summary>
    public static IReadOnlyList<RegistryRecord> InstalledPrograms() =>
    [
        .. ReadChildren(UninstallPath),
        .. ReadChildren(UninstallPath, RegistryHive.LocalMachine, RegistryView.Registry64),
        .. ReadChildren(UninstallPath, RegistryHive.CurrentUser, RegistryView.Default),
    ];

    /// <summary>Reads each key below a machine-wide 32-bit path. Empty when the path doesn't exist.</summary>
    public static IReadOnlyList<RegistryRecord> ReadChildren(string path) =>
        ReadChildren(path, RegistryHive.LocalMachine, RegistryView.Registry32);

    private static List<RegistryRecord> ReadChildren(string path, RegistryHive hive, RegistryView view)
    {
        using var root = RegistryKey.OpenBaseKey(hive, view);
        using var parent = root.OpenSubKey(path);
        if (parent is null)
        {
            return [];
        }

        var records = new List<RegistryRecord>();
        foreach (var name in parent.GetSubKeyNames())
        {
            try
            {
                using var key = parent.OpenSubKey(name);
                if (key is not null)
                {
                    records.Add(new RegistryRecord(name, ReadValues(key)));
                }
            }
            catch (SecurityException)
            {
                // Some programs let only administrators read their entry. The others still count.
            }
        }

        return records;
    }

    private static Dictionary<string, string> ReadValues(RegistryKey key) => key
        .GetValueNames()
        .ToDictionary(name => name, name => key.GetValue(name)?.ToString() ?? "", StringComparer.OrdinalIgnoreCase);
}
