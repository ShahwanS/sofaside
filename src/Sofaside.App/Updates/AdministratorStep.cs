using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.App.Updates;

/// <summary>
/// Replaces the files in a folder that only administrators may change, such as Program Files. Only this step runs as
/// one: Sofaside itself, and the games it starts, never should.
/// </summary>
/// <param name="Folder">Where Sofaside is installed.</param>
internal sealed record AdministratorStep(string Folder)
{
    private const string Option = "--replace-files";

    public static AdministratorStep? From(IReadOnlyList<string> arguments) =>
        arguments is [Option, var folder] ? new AdministratorStep(folder) : null;

    /// <summary>Windows asks the user, and this waits until it's done.</summary>
    /// <exception cref="Win32Exception">The user said no.</exception>
    /// <exception cref="IOException">It couldn't be done. The old files are still there.</exception>
    public void Ask()
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!, [Option, Folder])
        {
            UseShellExecute = true,
            Verb = "runas",
        };
        using var process = Process.Start(start) ?? throw new IOException("The administrator's step didn't start.");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new IOException("The administrator's step couldn't replace the files.");
        }
    }

    /// <summary>Runs as administrator.</summary>
    /// <returns>The exit code: 0 when everything was replaced, 1 when nothing was.</returns>
    public int Run()
    {
        try
        {
            FileReplacement.Run(AppContext.BaseDirectory, Folder);
            return 0;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return 1;
        }
    }
}
