using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Alcove.Core.Stores;

namespace Alcove.Infrastructure.Pictures;

/// <summary>Turns a picture's address into a file on this PC, downloading it the first time.</summary>
public sealed class PictureFiles(string folder, HttpClient http, LogFile log) : IDisposable
{
    private const int ParallelDownloads = 6;
    private readonly SemaphoreSlim _downloads = new(ParallelDownloads);
    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _running = new();

    public void Dispose() => _downloads.Dispose();

    /// <summary>The file's path, or null when the picture doesn't exist or can't be fetched now.</summary>
    /// <param name="source">A file or a web address.</param>
    /// <param name="mayDownload">When false, only pictures that are already here are returned.</param>
    public async Task<string?> GetAsync(string source, bool mayDownload)
    {
        if (!IsWebAddress(source))
        {
            // After the app's folder was moved, a kept picture is still in this folder under the same name.
            var moved = Path.Combine(folder, Path.GetFileName(source));
            return File.Exists(source) ? source : File.Exists(moved) ? moved : null;
        }

        var file = Path.Combine(folder, NameFor(source));
        if (File.Exists(file))
        {
            return file;
        }

        if (!mayDownload)
        {
            return null;
        }

        // Several covers may ask for the same picture at once; they share one download.
        var download = _running.GetOrAdd(source, _ => new Lazy<Task<string?>>(() => DownloadAsync(source, file)));
        try
        {
            return await download.Value.ConfigureAwait(false);
        }
        finally
        {
            _running.TryRemove(source, out _);
        }
    }

    /// <summary>
    /// Copies a picture the user chose, named after what is in it: another picture never gets the same name, and
    /// keeping the same one twice changes nothing.
    /// </summary>
    public string Keep(string path)
    {
        var content = File.ReadAllBytes(path);
        var copy = Path.Combine(folder, Convert.ToHexString(SHA256.HashData(content)));
        if (!File.Exists(copy))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(copy, content);
        }

        return copy;
    }

    /// <summary>
    /// Copies the pictures an import refers to, so they survive the other app being removed.
    /// </summary>
    public StoreScan KeepCopies(StoreScan scan) => scan with
    {
        Games = scan.Games.Select(game => game with
        {
            Artwork = game.Artwork with
            {
                Cover = KeepCopy(game.Artwork.Cover),
                Background = KeepCopy(game.Artwork.Background),
            },
        }).ToList(),
    };

    private static bool IsWebAddress(string source) =>
        source.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || source.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    /// <summary>A file name that is always valid. The part after "?" only says how fresh the picture is.</summary>
    private static string NameFor(string source) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Split('?')[0])))[..40];

    private string? KeepCopy(string? source)
    {
        if (source is null || IsWebAddress(source))
        {
            return source;
        }

        if (!File.Exists(source))
        {
            return null;
        }

        Directory.CreateDirectory(folder);
        var copy = Path.Combine(folder, NameFor(source));
        File.Copy(source, copy, overwrite: true);
        return copy;
    }

    private async Task<string?> DownloadAsync(string address, string file)
    {
        await _downloads.WaitAsync().ConfigureAwait(false);
        try
        {
            using var response = await http.GetAsync(address).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType is not { } type
                || !type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            Directory.CreateDirectory(folder);
            var unfinished = $"{file}.{Guid.NewGuid():N}";
            var picture = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            await File.WriteAllBytesAsync(unfinished, picture).ConfigureAwait(false);
            File.Move(unfinished, file, overwrite: true);
            return file;
        }
        catch (Exception problem) when (problem is HttpRequestException or TaskCanceledException or IOException)
        {
            log.Write($"Couldn't download {address}", problem);
            return null;
        }
        finally
        {
            _downloads.Release();
        }
    }
}
