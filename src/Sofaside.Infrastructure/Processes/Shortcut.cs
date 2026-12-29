using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Sofaside.Core.Games;

namespace Sofaside.Infrastructure.Processes;

/// <summary>Reads and writes Windows' shortcut files. Windows only offers an old COM interface for them.</summary>
public static class Shortcut
{
    private const int LongestText = 4096;

    /// <returns>What the shortcut starts, or null when that isn't a program, like for apps from Microsoft.</returns>
    public static LaunchTarget? Read(string file)
    {
        var link = (IShellLink)new ShellLink();
        try
        {
            ((IPersistFile)link).Load(file, 0);
            var program = ReadText(text => link.GetPath(text, text.Capacity, 0, 0));
            return program is null
                ? null
                : new LaunchTarget(
                    program,
                    ReadText(text => link.GetArguments(text, text.Capacity)),
                    ReadText(text => link.GetWorkingDirectory(text, text.Capacity)) ?? Path.GetDirectoryName(program));
        }
        catch (Exception problem) when (problem is COMException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    public static void Write(string file, LaunchTarget target, string description)
    {
        var link = (IShellLink)new ShellLink();
        try
        {
            link.SetPath(target.Path);
            link.SetArguments(target.Arguments ?? "");
            link.SetWorkingDirectory(target.WorkingFolder ?? Path.GetDirectoryName(target.Path)!);
            link.SetDescription(description);
            ((IPersistFile)link).Save(file, fRemember: true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    private static string? ReadText(Action<StringBuilder> read)
    {
        var text = new StringBuilder(LongestText);
        read(text);
        return text.Length > 0 ? text.ToString() : null;
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    /// <summary>The order of these lines is fixed by Windows, so unused ones have to stay.</summary>
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, nint data, uint flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(nint window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
