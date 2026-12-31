using System.Security.Cryptography;
using System.Text;

namespace Sofaside.Infrastructure.Pictures;

/// <summary>Turns a picture's address into a file on this PC, downloading it the first time.</summary>
public sealed class PictureFiles(string folder, HttpClient http, LogFile log) : IDisposable
{
    private const int ParallelDownloads = 6;
    private readonly SemaphoreSlim _downloads = new(ParallelDownloads);
    private readonly Dictionary<string, Download> _running = [];

    public void Dispose() => _downloads.Dispose();

    /// <summary>The file's path, or null when the picture doesn't exist or can't be fetched now.</summary>
    /// <param name="source">A file or a web address.</param>
    /// <param name="mayDownload">When false, only pictures that are already here are returned.</param>
    /// <param name="cancellation">Ends the wait. A download that nobody waits for any more never begins.</param>
    public async Task<string?> GetAsync(
        string source, bool mayDownload, CancellationToken cancellation = default)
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
        Download? download;
        lock (_running)
        {
            if (!_running.TryGetValue(source, out download))
            {
                download = _running[source] = new Download();
                download.Work = DownloadAsync(source, file, download);
            }

            download.Waiting++;
        }

        try
        {
            return await download.Work.WaitAsync(cancellation).ConfigureAwait(false);
        }
        finally
        {
            Leave(source, download);
        }
    }

    private void Leave(string source, Download download)
    {
        lock (_running)
        {
            if (--download.Waiting == 0)
            {
                download.IsAbandoned = true;
                if (_running.GetValueOrDefault(source) == download)
                {
                    _running.Remove(source);
                }
            }
        }
    }

    /// <summary>
    /// Copies a picture the user chose, named after what is in it: another picture never gets the same name, and
    /// keeping the same one twice changes nothing.
    /// </summary>
    public string Keep(string path) => Keep(File.ReadAllBytes(path));

    public string Keep(byte[] content)
    {
        var copy = Path.Combine(folder, Convert.ToHexString(SHA256.HashData(content)));
        if (!File.Exists(copy))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(copy, content);
        }

        return copy;
    }

    private static bool IsWebAddress(string source) =>
        source.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || source.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    /// <summary>A file name that is always valid. The part after "?" only says how fresh the picture is.</summary>
    private static string NameFor(string source) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Split('?')[0])))[..40];

    private async Task<string?> DownloadAsync(string address, string file, Download download)
    {
        await _downloads.WaitAsync().ConfigureAwait(false);
        try
        {
            if (download.IsAbandoned)
            {
                return null;
            }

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

    private sealed class Download
    {
        /// <summary>Set right after it is made, before anyone else can see it.</summary>
        public Task<string?> Work { get; set; } = Task.FromResult<string?>(null);

        public int Waiting { get; set; }

        public volatile bool IsAbandoned;
    }
}
