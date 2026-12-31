using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sofaside.Infrastructure.Processes;

/// <summary>Closes programs: first the way the X of a window does, and then by force.</summary>
public static partial class ProgramCloser
{
    private const int CloseMessage = 0x0010;

    /// <returns>False when the program has no window to ask, or Windows doesn't allow it.</returns>
    public static bool Ask(int program)
    {
        var wasAsked = false;
        EnumWindows(
            (window, extra) =>
            {
                _ = GetWindowThreadProcessId(window, out var owner);
                if (owner == program && IsWindowVisible(window))
                {
                    wasAsked |= PostMessage(window, CloseMessage, 0, 0);
                }

                return true;
            },
            0);
        return wasAsked;
    }

    /// <returns>False when Windows or the program's own protection refuses.</returns>
    public static bool Force(int program)
    {
        try
        {
            using var process = Process.GetProcessById(program);
            process.Kill();
            return true;
        }
        catch (ArgumentException)
        {
            // It closed by itself a moment ago.
            return true;
        }
        catch (Exception problem) when (problem is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowVisitor(nint window, nint extra);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(WindowVisitor visitor, nint extra);

    [LibraryImport("user32")]
    private static partial uint GetWindowThreadProcessId(nint window, out int program);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, int message, nint first, nint second);
}
