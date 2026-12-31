using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Sofaside.App.Startup;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Processes;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.App.Updates;

/// <summary>
/// The last step of an update. A program can't replace its own files while it runs, so the new Sofaside, still in its
/// waiting place, does it: it waits until the old one has closed, takes its place, and starts there.
/// </summary>
/// <param name="Folder">Where Sofaside is installed.</param>
/// <param name="Data">Where its data is.</param>
/// <param name="OldProcess">The Sofaside that is closing.</param>
/// <param name="OpensAgain">False when the user closed Sofaside instead of asking for the update.</param>
internal sealed record UpdateHandover(string Folder, string Data, int OldProcess, bool OpensAgain)
{
    /// <summary>Up while files are being replaced. One opened meanwhile waits, or it would mix versions.</summary>
    public const string InstallingSign = "Sofaside.Installing";

    private const string Option = "--take-over";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public static UpdateHandover? From(IReadOnlyList<string> arguments) =>
        arguments is [Option, var folder, var data, var process, var opensAgain]
            && int.TryParse(process, out var id) && bool.TryParse(opensAgain, out var opens)
            ? new UpdateHandover(folder, data, id, opens)
            : null;

    /// <summary>Starts the new version, which then waits for this one to close.</summary>
    public void Start(string newProgram) => Process.Start(
        newProgram, [Option, Folder, Data, $"{OldProcess}", $"{OpensAgain}"]).Dispose();

    /// <summary>Runs in the new version. When it can't be done, the old version simply stays.</summary>
    public void Finish()
    {
        var folders = new AppFolders(Data);
        var log = new LogFile(folders.LogFile("update"));
        var helper = new HoursHelper(Folder, folders);
        var countedHours = false;
        using var installing = Sign.PutUp(InstallingSign);
        try
        {
            WaitFor(OldProcess);
            if (Sign.IsUp(SingleInstance.AppName))
            {
                throw new TimeoutException("Sofaside was opened again. It gets the new version when it closes.");
            }

            countedHours = helper.Stop(Patience);
            if (FolderAccess.CanWrite(Folder))
            {
                FileReplacement.Run(AppContext.BaseDirectory, Folder);
            }
            else
            {
                new AdministratorStep(Folder).Ask();
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or TimeoutException
            or Win32Exception)
        {
            log.Write("Couldn't install the new version", problem);
        }

        try
        {
            if (countedHours)
            {
                helper.Start();
            }

            installing.Dispose();
            if (OpensAgain)
            {
                Reopen();
            }
        }
        catch (Win32Exception problem)
        {
            log.Write("Couldn't open Sofaside after the update", problem);
        }
    }

    private void Reopen()
    {
        // The data folder is only named when it isn't the usual one, because this ends up in the taskbar's menu.
        var isUsual = Path.GetFullPath(Path.Combine(Folder, "data")) == Path.GetFullPath(Data);
        Process.Start(Path.Combine(Folder, "Sofaside.exe"), isUsual ? [] : ["--data", Data]).Dispose();
    }

    private static void WaitFor(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            if (!process.WaitForExit(Patience))
            {
                throw new TimeoutException("The old Sofaside didn't close.");
            }
        }
        catch (ArgumentException)
        {
            // It has already closed.
        }
    }
}
