using System.Security;
using Microsoft.Win32;

namespace Alcove.Stores.Reading;

/// <summary>One registry key as plain text values. Tests build these by hand.</summary>
public sealed record RegistryRecord(string Name, IReadOnlyDictionary<string, string> Values)
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public string? this[string value] =>
        Values.TryGetValue(value, out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    /// <summary>Windows' own uninstall list. Every store registers its games there as 32-bit programs.</summary>
    public static IReadOnlyList<RegistryRecord> InstalledPrograms() => ReadChildren(UninstallPath);

    /// <summary>Reads each key below a machine-wide 32-bit path. Empty when the path doesn't exist.</summary>
    public static IReadOnlyList<RegistryRecord> ReadChildren(string path)
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var parent = machine.OpenSubKey(path);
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
