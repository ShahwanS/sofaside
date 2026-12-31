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
    Available,
    Downloading,
    Ready,
    Failed,
}

/// <summary>
/// Keeps Sofaside itself up to date: looks once a day, downloads when the user wants that, and installs when they close
/// Sofaside. Use it from the window's thread.
/// </summary>
internal sealed class AppUpdates(UpdateSource source, UpdateFolder folder, LogFile log)
{
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromDays(1);

    private DateTimeOffset _looked;
    private Update? _found;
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

    /// <summary>Whether Windows asks for an administrator, because of the folder Sofaside is in.</summary>
    public bool NeedsPermission { get; private set; }

    public bool IsDue => State != UpdateState.Ready && DateTimeOffset.Now - _looked >= BetweenLooks;

    /// <param name="downloads">Whether to get a new version at once, instead of only telling about it.</param>
    /// <param name="cancellation">Stops looking.</param>
    public Task LookAsync(bool downloads, CancellationToken cancellation) => TryAsync(async () =>
    {
        _looked = DateTimeOffset.Now;
        folder.CleanUp(Current);
        FileReplacement.CleanUp(AppContext.BaseDirectory);
        _found = await source.FindAsync(Current, cancellation);
        Next = _found?.Version;
        if (_found is not null && downloads)
        {
            await DownloadAsync(_found, cancellation);
            return;
        }

        Become(_found is null ? UpdateState.UpToDate : UpdateState.Available);
    });

    /// <summary>Gets the version that was found.</summary>
    public Task GetAsync(CancellationToken cancellation) =>
        _found is { } update ? TryAsync(() => DownloadAsync(update, cancellation)) : Task.CompletedTask;

    private async Task TryAsync(Func<Task> work)
    {
        if (State is UpdateState.Downloading or UpdateState.Ready)
        {
            return;
        }

        try
        {
            await work();
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or IOException
            or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            log.Write("Couldn't get the newest version", problem);
            Become(UpdateState.Failed);
        }
    }

    private async Task DownloadAsync(Update update, CancellationToken cancellation)
    {
        Progress = 0;
        Become(UpdateState.Downloading);
        _newProgram = await folder.PrepareAsync(update, new Progress<double>(ShowProgress), cancellation);
        NeedsPermission = !FolderAccess.CanWrite(AppContext.BaseDirectory);
        Become(UpdateState.Ready);
    }

    /// <summary>Lets the new version take over as soon as this one has closed.</summary>
    /// <param name="folders">Where the data is.</param>
    /// <param name="opensAgain">
    /// Whether the user asked for it. When they only closed Sofaside, Windows shouldn't suddenly ask for permission.
    /// </param>
    /// <returns>False when there is none, or when it didn't start.</returns>
    public bool InstallAfterClosing(AppFolders folders, bool opensAgain)
    {
        if (_newProgram is null || (NeedsPermission && !opensAgain))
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
