using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Sofaside.Infrastructure.Downloads;

/// <summary>Downloads large files, and goes on where it stopped last time.</summary>
public sealed class FileDownloader(HttpClient http)
{
    private const int BufferSize = 1 << 20;
    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Until everything has arrived and is checked, the file has another name. So one with its real name is good.
    /// </summary>
    /// <param name="address">Where it is.</param>
    /// <param name="path">Where it goes.</param>
    /// <param name="sum">Its MD5 or SHA-256, or null when nobody knows. The length tells which one it is.</param>
    /// <param name="onProgress">Called with the number of bytes that are here so far.</param>
    /// <param name="cancellation">Stops, and keeps what is here.</param>
    /// <exception cref="InvalidDataException">It arrived damaged. The next try starts over.</exception>
    public async Task DownloadAsync(
        Uri address, string path, string? sum, Action<long> onProgress, CancellationToken cancellation)
    {
        if (File.Exists(path))
        {
            onProgress(new FileInfo(path).Length);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var unfinished = path + ".part";
        await FetchAsync(address, unfinished, onProgress, cancellation).ConfigureAwait(false);
        if (sum is not null && !await IsIntactAsync(unfinished, sum, cancellation).ConfigureAwait(false))
        {
            File.Delete(unfinished);
            throw new InvalidDataException($"{Path.GetFileName(path)} arrived damaged.");
        }

        File.Move(unfinished, path);
    }

    [SuppressMessage(
        "Security", "CA5351", Justification = "Finds damage, not attackers. Stores publish no other sum.")]
    private static async Task<bool> IsIntactAsync(string path, string sum, CancellationToken cancellation)
    {
        await using var file = File.OpenRead(path);
        var actual = sum.Length == SHA256.HashSizeInBytes * 2
            ? await SHA256.HashDataAsync(file, cancellation).ConfigureAwait(false)
            : await MD5.HashDataAsync(file, cancellation).ConfigureAwait(false);
        return Convert.ToHexString(actual).Equals(sum, StringComparison.OrdinalIgnoreCase);
    }

    private async Task FetchAsync(
        Uri address, string path, Action<long> onProgress, CancellationToken cancellation)
    {
        await using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("identity"));
        if (file.Length > 0)
        {
            request.Headers.Range = new RangeHeaderValue(file.Length, null);
        }

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation)
            .ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // Nothing is left to send: it was complete, but Sofaside closed before checking it.
            return;
        }

        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.PartialContent)
        {
            file.Seek(0, SeekOrigin.End);
        }
        else
        {
            file.SetLength(0);
        }

        var expected = file.Position + response.Content.Headers.ContentLength;
        await using var content = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        await CopyAsync(content, file, onProgress, cancellation).ConfigureAwait(false);
        if (expected is not null && file.Position != expected)
        {
            throw new IOException("The connection ended early.");
        }
    }

    private static async Task CopyAsync(
        Stream from, FileStream to, Action<long> onProgress, CancellationToken cancellation)
    {
        var buffer = new byte[BufferSize];
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        while (true)
        {
            onProgress(to.Position);
            silence.CancelAfter(LongestSilence);
            int read;
            try
            {
                read = await from.ReadAsync(buffer, silence.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                throw new IOException("The connection went silent.");
            }

            if (read == 0)
            {
                return;
            }

            await to.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
        }
    }
}
