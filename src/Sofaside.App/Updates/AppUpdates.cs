using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.App.Updates;

internal enum UpdateState
{
    UpToDate,
    Downloading,
    Ready,
    Failed,
}

/// <summary>
/// Keeps Sofaside itself up to date: looks once a day, downloads in the background, and installs when the user closes
/// Sofaside. Use it from the window's thread.
/// </summary>
internal sealed class AppUpdates(UpdateSource source, UpdateFolder folder, LogFile log)
{
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromDays(1);

    private DateTimeOffset _looked;
    private string? _newProgram;

    public event EventHandler? Changed;

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version is { } version
        ? new Version(version.Major, version.Minor, version.Build)
        : new Version(0, 0, 0);

    public UpdateState State { get; private set; }

    /// <summary>The version that is on its way or waiting.</summary>
    public Version? Next { get; private set; }

    /// <summary>How much of it is here, from 0 to 1.</summary>
    public double Progress { get; private set; }

    public bool IsDue => State != UpdateState.Ready && DateTimeOffset.Now - _looked >= BetweenLooks;

    public async Task LookAsync(CancellationToken cancellation)
    {
        if (State is UpdateState.Downloading or UpdateState.Ready)
        {
            return;
        }

        _looked = DateTimeOffset.Now;
        try
        {
            folder.CleanUp(Current);
            FileReplacement.CleanUp(AppContext.BaseDirectory);
            if (await source.FindAsync(Current, cancellation) is not { } update)
            {
                Become(UpdateState.UpToDate);
                return;
            }

            Progress = 0;
            Next = update.Version;
            Become(UpdateState.Downloading);
            _newProgram = await folder.PrepareAsync(update, new Progress<double>(ShowProgress), cancellation);
            Become(UpdateState.Ready);
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or IOException
            or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            log.Write("Couldn't get the newest version", problem);
            Become(UpdateState.Failed);
        }
    }

    /// <summary>Lets the new version take over as soon as this one has closed.</summary>
    /// <returns>False when there is none, or when it didn't start.</returns>
    public bool InstallAfterClosing(AppFolders folders, bool opensAgain)
    {
        if (_newProgram is null)
        {
            return false;
        }

        var program = _newProgram;
        _newProgram = null;
        try
        {
            new UpdateHandover(AppContext.BaseDirectory, folders.Data, Environment.ProcessId, opensAgain)
                .Start(program);
            return true;
        }
        catch (Win32Exception problem)
        {
            log.Write("Couldn't start the new version", problem);
            return false;
        }
    }

    private void ShowProgress(double progress)
    {
        // Reports arrive for every megabyte. Only a visible step is worth drawing.
        if (progress - Progress >= 0.01)
        {
            Progress = progress;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Become(UpdateState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
