using Microsoft.Win32;

namespace Sofaside.Stores.Reading;

/// <summary>One registry key as plain text values. Tests build these by hand.</summary>
public sealed record RegistryRecord(string Name, IReadOnlyDictionary<string, string> Values)
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private static readonly RegistryFolder[] UninstallLists =
    [
        new(UninstallPath),
        new(UninstallPath, RegistryHive.LocalMachine, RegistryView.Registry64),
        new(UninstallPath, RegistryHive.CurrentUser, RegistryView.Default),
    ];

    public string? this[string value] =>
        Values.TryGetValue(value, out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    /// <summary>
    /// Windows' own uninstall list. It has three parts: 32-bit programs, 64-bit programs and those of this user only.
    /// </summary>
    public static IReadOnlyList<RegistryRecord> InstalledPrograms() =>
        UninstallLists.SelectMany(list => list.Read()).ToList();
}
