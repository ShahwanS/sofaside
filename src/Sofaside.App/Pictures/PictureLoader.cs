using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Pictures;

namespace Sofaside.App.Pictures;

/// <summary>Reads pictures away from the window's thread, at the size they are shown.</summary>
internal sealed class PictureLoader(PictureFiles files, SmallPictures copies, Func<bool> mayDownload, LogFile log)
    : IDisposable
{
    private const int ParallelReads = 4;
    private const long MemoryLimit = 64L * 1024 * 1024;

    /// <summary>A picture only this much wider than wanted is read as it is.</summary>
    private const double WorthACopy = 1.2;

    private readonly SemaphoreSlim _reads = new(ParallelReads);
    private readonly PictureMemory _memory = new(MemoryLimit);
    private readonly ConcurrentDictionary<string, bool> _missing = new();

    /// <summary>The first picture that can be shown, or null. Finished at once if it is in memory.</summary>
    /// <param name="sources">Files and web addresses, the best first.</param>
    /// <param name="width">How many pixels wide it is shown.</param>
    /// <param name="isLogo">Cuts off the empty border, and passes over a banner that isn't a logo.</param>
    /// <param name="cancellation">For a picture that went off the screen before its turn came.</param>
    public async Task<BitmapSource?> LoadAsync(
        IEnumerable<string?> sources, int width, bool isLogo = false, CancellationToken cancellation = default)
    {
        foreach (var source in sources.OfType<string>().Where(source => !_missing.ContainsKey(source)))
        {
            var key = new PictureKey(source, width, isLogo);
            if (_memory.Find(key) is { } known)
            {
                return known;
            }

            BitmapSource? picture;
            try
            {
                picture = await Task.Run(() => LoadOneAsync(key, cancellation), cancellation);
            }
            catch (OperationCanceledException)
            {
                return null;
            }

            if (picture is not null)
            {
                _memory.Keep(key, picture);
                return picture;
            }

            // Without permission to download, it may still turn up once the user allows it.
            if (mayDownload())
            {
                _missing[source] = true;
            }
        }

        return null;
    }

    /// <summary>For when a game starts, which needs the memory more.</summary>
    public void FreeMemory() => _memory.Clear();

    public void Dispose() => _reads.Dispose();

    /// <summary>Has its own stream: a lazy decoder keeps reading from the one it was given.</summary>
    private static int ReadWidth(string path)
    {
        using var stream = File.OpenRead(path);
        return BitmapDecoder
            .Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None)
            .Frames[0]
            .PixelWidth;
    }

    private async Task<BitmapSource?> LoadOneAsync(PictureKey key, CancellationToken cancellation)
    {
        if (await files.GetAsync(key.Source, mayDownload(), cancellation).ConfigureAwait(false) is not { } path)
        {
            return null;
        }

        await _reads.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            var picture = Read(path, key.Width);
            return key.IsLogo ? PictureTools.TakeLogo(picture) : picture;
        }
        catch (Exception problem) when (problem is IOException or NotSupportedException or ArgumentException
            or UnauthorizedAccessException or OverflowException or COMException)
        {
            log.Write($"Couldn't show the picture {key.Source}", problem);
            return null;
        }
        finally
        {
            _reads.Release();
        }
    }

    private BitmapImage Read(string path, int width)
    {
        var copy = copies.PathFor(path, width);
        if (copies.Read(copy) is { } small)
        {
            return small;
        }

        var original = ReadWidth(path);
        if (original <= width * WorthACopy)
        {
            return PictureTools.Decode(path, original > width ? width : null);
        }

        var picture = PictureTools.Decode(path, width);
        copies.Keep(picture, copy);
        return picture;
    }
}
