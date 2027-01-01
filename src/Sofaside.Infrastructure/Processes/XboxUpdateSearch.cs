using System.Runtime.InteropServices;

namespace Sofaside.Infrastructure.Processes;

/// <summary>
/// Asks Windows whether the Microsoft Store has a newer version of an installed game. It only asks: nothing is
/// downloaded. Called by hand, because the ready-made way would add 25 MB to Sofaside.
/// </summary>
public static unsafe partial class XboxUpdateSearch
{
    private const string Library = "combase";
    private const string Names = "Windows.ApplicationModel.Store.Preview.InstallControl.";

    // Where each function is in its interface. Every interface starts with the same six.
    private const int DownloadByItself = 7;
    private const int SearchForUpdates = 8;
    private const int Status = 7;
    private const int Result = 8;

    private static readonly Guid Manager = new("c9e7d408-f27a-4471-b2f4-e76efcbebcca");
    private static readonly Guid Options = new("26f0b02f-c2f3-4aea-af8c-6308dd9db85f");
    private static readonly Guid DownloadOption = new("f4646e08-ed26-4bf9-9679-48f628e53df8");
    private static readonly Guid Operation = new("00000036-0000-0000-c000-000000000046");
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    private enum Progress
    {
        Started,
        Completed,
    }

    /// <param name="product">What the Microsoft Store calls the game, like "9PGW18NPBZV5".</param>
    /// <param name="cancellation">Stops waiting.</param>
    /// <exception cref="InvalidOperationException">Windows couldn't say.</exception>
    public static Task<bool> HasUpdateAsync(string product, CancellationToken cancellation) =>
        Task.Run(() => HasUpdate(product, cancellation), cancellation);

    private static bool HasUpdate(string product, CancellationToken cancellation)
    {
        nint manager = 0, options = 0, download = 0, search = 0, name = 0;
        try
        {
            manager = Create("AppInstallManager", Manager);
            options = Create("AppUpdateOptions", Options);
            Check(Marshal.QueryInterface(options, DownloadOption, out download));
            Check(((delegate* unmanaged[Stdcall]<nint, byte, int>)Function(download, DownloadByItself))(download, 0));
            Check(WindowsCreateString(product, product.Length, out name));
            Check(((delegate* unmanaged[Stdcall]<nint, nint, nint, nint, nint, nint, nint*, int>)
                Function(manager, SearchForUpdates))(manager, name, 0, 0, 0, options, &search));
            WaitFor(search, cancellation);

            nint found = 0;
            Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Function(search, Result))(search, &found));
            Release(found);
            return found != 0;
        }
        finally
        {
            Release(search);
            Release(download);
            Release(options);
            Release(manager);
            _ = WindowsDeleteString(name);
        }
    }

    private static void WaitFor(nint search, CancellationToken cancellation)
    {
        Check(Marshal.QueryInterface(search, Operation, out var operation));
        try
        {
            var giveUpAt = DateTime.UtcNow + LongestWait;
            var progress = Progress.Started;
            while (progress == Progress.Started && DateTime.UtcNow < giveUpAt)
            {
                cancellation.ThrowIfCancellationRequested();
                Thread.Sleep(100);
                Check(((delegate* unmanaged[Stdcall]<nint, Progress*, int>)
                    Function(operation, Status))(operation, &progress));
            }

            if (progress != Progress.Completed)
            {
                throw new InvalidOperationException("Windows couldn't look for an update.");
            }
        }
        finally
        {
            Release(operation);
        }
    }

    private static nint Create(string type, Guid wanted)
    {
        var fullName = Names + type;
        Check(WindowsCreateString(fullName, fullName.Length, out var name));
        var result = RoActivateInstance(name, out var created);
        _ = WindowsDeleteString(name);
        Check(result);
        try
        {
            Check(Marshal.QueryInterface(created, wanted, out var found));
            return found;
        }
        finally
        {
            Release(created);
        }
    }

    private static void* Function(nint instance, int place) => (*(void***)instance)[place];

    private static void Release(nint instance)
    {
        if (instance != 0)
        {
            _ = Marshal.Release(instance);
        }
    }

    private static void Check(int result)
    {
        if (result < 0)
        {
            throw new InvalidOperationException($"Windows couldn't look for an update (0x{result:x8}).");
        }
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string text, int length, out nint created);

    [LibraryImport(Library)]
    private static partial int WindowsDeleteString(nint text);

    [LibraryImport(Library)]
    private static partial int RoActivateInstance(nint name, out nint created);
}
