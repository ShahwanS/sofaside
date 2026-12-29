using System.Diagnostics;

namespace Sofaside.Infrastructure.Processes;

/// <summary>Runs a game's installer. Windows itself asks the user for permission if it needs that.</summary>
public static class InstallerProgram
{
    /// <returns>What the program answered at the end. 0 means that it worked.</returns>
    /// <exception cref="System.ComponentModel.Win32Exception">It couldn't start, or the user said no.</exception>
    public static async Task<int> RunAsync(string path, string options)
    {
        using var program = Process.Start(new ProcessStartInfo(path, options)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(path),
        }) ?? throw new InvalidOperationException("The installer didn't start.");
        await program.WaitForExitAsync().ConfigureAwait(false);
        return program.ExitCode;
    }
}
