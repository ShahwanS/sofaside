using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Alcove.Infrastructure.Processes;

/// <summary>Adds Alcove to the Start menu. Windows only offers an old COM interface for making shortcuts.</summary>
/// <param name="menuFolder">Where the Start menu keeps its shortcuts.</param>
/// <param name="program">The program to start.</param>
public sealed class StartMenuShortcut(string menuFolder, string program)
{
    public static string DefaultFolder => Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    public string FilePath => Path.Combine(menuFolder, "Alcove.lnk");

    public void Create()
    {
        var link = (IShellLink)new ShellLink();
        try
        {
            link.SetPath(program);
            link.SetWorkingDirectory(Path.GetDirectoryName(program)!);
            link.SetDescription("All your games in one place");
            ((IPersistFile)link).Save(FilePath, fRemember: true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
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
