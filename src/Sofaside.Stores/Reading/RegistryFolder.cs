using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Sofaside.Stores.Reading;

/// <summary>
/// The keys below one place in the registry. Reading hundreds of them takes a while and several stores ask every few
/// seconds, so it only reads again after Windows said that something changed.
/// </summary>
/// <param name="path">Where it is.</param>
/// <param name="hive">For everyone on this PC, or only for this user.</param>
/// <param name="view">Windows keeps 32-bit and 64-bit programs apart.</param>
public sealed partial class RegistryFolder(
    string path, RegistryHive hive = RegistryHive.LocalMachine, RegistryView view = RegistryView.Registry32)
    : IDisposable
{
    private readonly Lock _oneAtATime = new();
    private readonly AutoResetEvent _changed = new(false);
    private RegistryKey? _folder;
    private IReadOnlyList<RegistryRecord>? _records;

    /// <summary>Empty when the place doesn't exist.</summary>
    public IReadOnlyList<RegistryRecord> Read()
    {
        lock (_oneAtATime)
        {
            if (_records is not null && !_changed.WaitOne(0))
            {
                return _records;
            }

            _folder?.Dispose();
            using var root = RegistryKey.OpenBaseKey(hive, view);
            _folder = root.OpenSubKey(path);
            if (_folder is null)
            {
                _records = null;
                return [];
            }

            // Asked before reading, so a change in the middle of it isn't missed.
            var isWatched = Watch(_folder.Handle);
            var records = ReadAll(_folder);
            _records = isWatched ? records : null;
            return records;
        }
    }

    public void Dispose()
    {
        _folder?.Dispose();
        _changed.Dispose();
    }

    private bool Watch(SafeRegistryHandle folder)
    {
        const int keysAndValues = 0x1 | 0x4;
        const int fromAnyThread = 0x10000000;
        return RegNotifyChangeKeyValue(
            folder, true, keysAndValues | fromAnyThread, _changed.SafeWaitHandle, true) == 0;
    }

    private static List<RegistryRecord> ReadAll(RegistryKey folder)
    {
        var records = new List<RegistryRecord>();
        foreach (var name in folder.GetSubKeyNames())
        {
            try
            {
                using var key = folder.OpenSubKey(name);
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

    [LibraryImport("advapi32")]
    private static partial int RegNotifyChangeKeyValue(
        SafeRegistryHandle key,
        [MarshalAs(UnmanagedType.Bool)] bool withSubkeys,
        int what,
        SafeWaitHandle changed,
        [MarshalAs(UnmanagedType.Bool)] bool returnsAtOnce);
}
