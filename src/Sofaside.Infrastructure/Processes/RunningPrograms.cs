using System.Runtime.InteropServices;

namespace Sofaside.Infrastructure.Processes;

/// <summary>One program that is running now.</summary>
public sealed record RunningProgram(int Id, string Path, DateTimeOffset StartedAt = default);

/// <summary>
/// Lists the paths of running programs. Asks Windows directly, because .NET's own Process class opens far more
/// than a path and this runs every few seconds.
/// </summary>
public sealed partial class RunningPrograms
{
    private const int QueryLimitedInformation = 0x1000;
    private const int MostProcesses = 4096;
    private const int LongestPath = 1024;

    private readonly int[] _ids = new int[MostProcesses];
    private readonly char[] _path = new char[LongestPath];
    private Dictionary<(int Id, long Created), RunningProgram> _known = [];

    public IReadOnlyList<RunningProgram> List()
    {
        if (!EnumProcesses(_ids, _ids.Length * sizeof(int), out var bytes))
        {
            return [];
        }

        var running = new Dictionary<(int, long), RunningProgram>();
        foreach (var id in _ids.AsSpan(0, bytes / sizeof(int)))
        {
            // Zero means the program belongs to Windows or has just closed. Neither is a game.
            var handle = OpenProcess(QueryLimitedInformation, false, id);
            if (handle == 0)
            {
                continue;
            }

            // Windows gives a number to another program later on, but never with the same start.
            if (GetProcessTimes(handle, out var created, out _, out _, out _)
                && (_known.GetValueOrDefault((id, created)) ?? Read(handle, id, created)) is { } program)
            {
                running[(id, created)] = program;
            }

            CloseHandle(handle);
        }

        _known = running;
        return [.. running.Values];
    }

    /// <summary>Asking for the path is the slow part, so it is done once for each program.</summary>
    private RunningProgram? Read(nint handle, int id, long created)
    {
        var length = _path.Length;
        return QueryFullProcessImageName(handle, 0, _path, ref length)
            ? new RunningProgram(id, new string(_path, 0, length), DateTimeOffset.FromFileTime(created))
            : null;
    }

    [LibraryImport("psapi")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumProcesses([Out] int[] ids, int size, out int bytesReturned);

    [LibraryImport("kernel32")]
    private static partial nint OpenProcess(int access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessTimes(
        nint handle, out long created, out long exited, out long inKernel, out long inProgram);

    [LibraryImport("kernel32", EntryPoint = "QueryFullProcessImageNameW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageName(nint handle, int flags, [Out] char[] path, ref int length);
}
