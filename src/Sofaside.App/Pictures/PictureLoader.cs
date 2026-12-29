using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Pictures;

namespace Sofaside.App.Pictures;

/// <summary>
/// Decodes pictures away from the window's thread, at the size they are shown. Holds them weakly: a picture that
/// nothing shows any more can be freed, and one that is still around is never decoded twice.
/// </summary>
internal sealed class PictureLoader(PictureFiles files, Func<bool> mayDownload, LogFile log) : IDisposable
{
    private const int ParallelDecodes = 4;
    private readonly SemaphoreSlim _decodes = new(ParallelDecodes);
    private readonly ConcurrentDictionary<(string Source, int Width), WeakReference<BitmapSource>> _shown = new();
    private readonly ConcurrentDictionary<string, bool> _missing = new();

    /// <summary>The first picture in the list that can be shown, or null.</summary>
    public async Task<BitmapSource?> LoadAsync(IEnumerable<string?> sources, int width)
    {
        foreach (var source in sources.OfType<string>().Where(source => !_missing.ContainsKey(source)))
        {
            if (_shown.TryGetValue((source, width), out var held) && held.TryGetTarget(out var known))
            {
                return known;
            }

            if (await Task.Run(() => LoadOneAsync(source, width)) is { } picture)
            {
                _shown[(source, width)] = new WeakReference<BitmapSource>(picture);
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

    private static BitmapImage Decode(string path, int width)
    {
        using var stream = File.OpenRead(path);
        var picture = new BitmapImage();
        picture.BeginInit();
        picture.CacheOption = BitmapCacheOption.OnLoad;
        picture.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        picture.StreamSource = stream;
        if (ReadWidth(path) > width)
        {
            picture.DecodePixelWidth = width;
        }

        picture.EndInit();
        picture.Freeze();
        return picture;
    }

    /// <summary>Has its own stream: a lazy decoder keeps reading from the one it was given.</summary>
    private static int ReadWidth(string path)
    {
        using var stream = File.OpenRead(path);
        return BitmapDecoder
            .Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None)
            .Frames[0]
            .PixelWidth;
    }

    private async Task<BitmapSource?> LoadOneAsync(string source, int width)
    {
        if (await files.GetAsync(source, mayDownload()).ConfigureAwait(false) is not { } path)
        {
            return null;
        }

        await _decodes.WaitAsync().ConfigureAwait(false);
        try
        {
            return Decode(path, width);
        }
        catch (Exception problem) when (problem is IOException or NotSupportedException or ArgumentException
            or UnauthorizedAccessException or OverflowException or COMException)
        {
            log.Write($"Couldn't show the picture {source}", problem);
            return null;
        }
        finally
        {
            _decodes.Release();
        }
    }

    public void Dispose() => _decodes.Dispose();
}
