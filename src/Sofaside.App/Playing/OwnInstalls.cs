using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using Sofaside.App.Accounts;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Downloads;

namespace Sofaside.App.Playing;

/// <summary>
/// Installs games without their store's launcher: downloads the installer, then lets it work by itself.
/// Use it from the window's thread. Only reading how far it is may happen anywhere.
/// </summary>
internal sealed class OwnInstalls(
    IOffersInstallers store,
    StoreAccounts accounts,
    FileDownloader downloader,
    Func<string> chooseRoot,
    LogFile log) : IReportsInstalls
{
    private const int MostTries = 5;

    /// <summary>The files are there twice for a moment: packed, and as the game.</summary>
    private const double SpacePerByte = 2.2;

    private readonly ConcurrentDictionary<string, Work> _works = new();

    /// <summary>Raised with something the user should know.</summary>
    public event EventHandler<string>? MessageShown;

    public StoreId Id => store.Store;

    /// <summary>Tests replace this, because they have no real installer.</summary>
    public required Func<string, string, Task<int>> RunInstaller { get; init; }

    public TimeSpan BetweenTries { get; init; } = TimeSpan.FromSeconds(8);

    public bool CanInstall(Game game) =>
        game.Store == Id && accounts.StatusOf(Id).State is AccountState.SignedIn or AccountState.Unreachable;

    /// <summary>True while something would stop if Sofaside closed.</summary>
    public bool IsBusy => _works.Values.Any(work => !work.IsPaused);

    public IReadOnlyList<InstallProgress> FindInstalls() =>
        _works.Select(work => new InstallProgress(work.Key, work.Value.Fraction, work.Value.IsPaused)).ToList();

    public bool IsWorkingOn(Game game) => game.Store == Id && _works.ContainsKey(game.StoreGameId);

    /// <summary>Starts, pauses or goes on.</summary>
    /// <returns>What to tell the user.</returns>
    public string Toggle(Game game)
    {
        if (!_works.TryGetValue(game.StoreGameId, out var work) || work.IsPaused)
        {
            work = new Work(work?.Root ?? chooseRoot()) { Fraction = work?.Fraction };
            _works[game.StoreGameId] = work;
            work.Task = InstallAsync(game, work);
            return $"Downloading {game.Name} to {work.Root}. Press again to pause.";
        }

        if (work.IsInstalling)
        {
            return $"{game.Name} is being installed. That can't be paused.";
        }

        work.IsPaused = true;
        work.Stop.Cancel();
        return $"Paused {game.Name}. Press again to go on.";
    }

    /// <summary>Until it is installed or paused.</summary>
    internal Task WaitAsync(Game game) =>
        _works.TryGetValue(game.StoreGameId, out var work) ? work.Task : Task.CompletedTask;

    /// <summary>Installers that are left over, for example because Sofaside was closed while one ran.</summary>
    public void CleanUp(IEnumerable<Game> installed)
    {
        foreach (var game in installed.Where(game => game.Store == Id && !_works.ContainsKey(game.StoreGameId)))
        {
            DeleteDownloads(DownloadsOf(game, chooseRoot()));
        }
    }

    private static string DownloadsOf(Game game, string root) =>
        Path.Combine(root, ".sofaside-downloads", game.StoreGameId);

    private async Task InstallAsync(Game game, Work work)
    {
        try
        {
            var downloads = DownloadsOf(game, work.Root);
            var installer = await DownloadAsync(game, downloads, work);
            work.IsInstalling = true;
            work.Fraction = null;
            var folder = InstallLocation.FolderFor(work.Root, game.Name, Id.Value);
            var answer = await RunInstaller(installer, store.OptionsFor(folder));
            if (answer != 0)
            {
                throw new InstallProblem($"The installer of {game.Name} stopped before it was done.");
            }

            DeleteDownloads(downloads);
            _works.TryRemove(game.StoreGameId, out _);
            Say($"{game.Name} is ready to play.");
        }
        catch (OperationCanceledException) when (work.Stop.IsCancellationRequested)
        {
            // The user paused it. What is here stays.
        }
        catch (Exception problem) when (problem is InstallProblem or Win32Exception or SignInRefusedException
            || IsTrouble(problem))
        {
            log.Write($"Couldn't install {game.Name}", problem);
            work.IsInstalling = false;
            work.IsPaused = true;
            Say(problem switch
            {
                InstallProblem => problem.Message,
                Win32Exception => $"Windows didn't start the installer of {game.Name}. Press again to retry.",
                SignInRefusedException => "Sign in again in Settings to install this game.",
                _ => $"Couldn't download {game.Name}. Press again to go on where it stopped.",
            });
        }
    }

    private static bool IsTrouble(Exception problem) => problem is HttpRequestException or IOException
        or InvalidDataException or JsonException or UnauthorizedAccessException or OperationCanceledException
        or InvalidOperationException;

    /// <returns>The program to run.</returns>
    private async Task<string> DownloadAsync(Game game, string folder, Work work)
    {
        for (var attempt = 1; ; attempt++)
        {
            var before = work.Fraction ?? 0;
            try
            {
                return await DownloadOnceAsync(game, folder, work);
            }
            catch (Exception problem) when (attempt < MostTries && !work.Stop.IsCancellationRequested
                && problem is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
            {
                // The next try asks for new addresses too, because they stop working after a while.
                log.Write($"Trying to download {game.Name} again", problem);
                attempt = work.Fraction > before ? 0 : attempt;
                await Task.Delay(BetweenTries, work.Stop.Token);
            }
        }
    }

    private async Task<string> DownloadOnceAsync(Game game, string folder, Work work)
    {
        var stop = work.Stop.Token;
        var files = await accounts.AskAsync(
            Id, session => store.FindInstallerAsync(game.StoreGameId, session, stop));
        if (files.FirstOrDefault(file => Path.GetExtension(file.Name) == ".exe") is not { } program)
        {
            throw new InstallProblem($"There is no installer of {game.Name} for Windows.");
        }

        var total = Math.Max(1, files.Sum(file => file.Size));
        Directory.CreateDirectory(folder);
        CheckSpace(folder, total);
        long done = 0;
        foreach (var file in files)
        {
            var before = done;
            await downloader.DownloadAsync(
                file.Address, Path.Combine(folder, file.Name), file.Md5, Report, stop);

            void Report(long here)
            {
                done = before + here;
                work.Fraction = Math.Min(1, (double)done / total);
            }
        }

        return Path.Combine(folder, program.Name);
    }

    private static void CheckSpace(string folder, long size)
    {
        var here = new DirectoryInfo(folder).EnumerateFiles().Sum(file => file.Length);
        var disk = new DriveInfo(Path.GetPathRoot(folder)!);
        var needed = (long)(size * SpacePerByte) - here;
        if (disk.AvailableFreeSpace < needed)
        {
            throw new InstallProblem(
                $"Disk {disk.Name} is too full. This needs {needed / 1e9:0.0} GB. You can choose another in Settings.");
        }
    }

    private void DeleteDownloads(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            log.Write("Couldn't delete an installer that isn't needed any more", problem);
        }
    }

    private void Say(string message) => MessageShown?.Invoke(this, message);

    /// <summary>Something the user can solve, in words for the user.</summary>
    private sealed class InstallProblem(string message) : Exception(message);

    private sealed class Work(string root)
    {
        private const double Unknown = -1;
        private double _fraction = Unknown;

        /// <summary>Stays the same when the user chooses another folder halfway.</summary>
        public string Root => root;

        public CancellationTokenSource Stop { get; } = new();

        public Task Task { get; set; } = Task.CompletedTask;

        /// <summary>Null while the installer runs, because that doesn't say how far it is.</summary>
        public double? Fraction
        {
            get => Volatile.Read(ref _fraction) is >= 0 and var fraction ? fraction : null;
            set => Volatile.Write(ref _fraction, value ?? Unknown);
        }

        public bool IsPaused { get; set; }

        public bool IsInstalling { get; set; }
    }
}
